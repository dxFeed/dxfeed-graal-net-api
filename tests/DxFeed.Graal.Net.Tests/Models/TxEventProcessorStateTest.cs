// <copyright file="TxEventProcessorStateTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;
using static DxFeed.Graal.Net.Events.EventFlags;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// The snapshot and transaction state machine of <see cref="TxEventProcessor{TE}"/>, with and without batch and
/// snapshot processing. The behaviour after a listener throws is in <see cref="TxEventProcessorTest"/>.
/// </summary>
[TestFixture]
public class TxEventProcessorStateTest
{
    private readonly List<(List<Order> Events, bool IsSnapshot)> _received = new();

    private static IEnumerable<TestCaseData> Params()
    {
        foreach (var isBatchProcessing in new[] { false, true })
        {
            foreach (var isSnapshotProcessing in new[] { false, true })
            {
                yield return new TestCaseData(isBatchProcessing, isSnapshotProcessing);
            }
        }
    }

    [SetUp]
    public void SetUp() =>
        _received.Clear();

    [TestCaseSource(nameof(Params))]
    public void SnapshotInOneBatchComesInOneCall(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(3, 30, SnapshotBegin), NewOrder(2, 20, 0), NewOrder(1, 10, SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 30.0, 20.0, 10.0 }));

            // Snapshot processing clears the flags of the events it keeps; plain notification passes them on.
            Assert.That(
                _received[0].Events.Select(e => e.EventFlags),
                Is.EqualTo(isSnapshotProcessing ? new[] { 0, 0, 0 } : new[] { SnapshotBegin, 0, SnapshotEnd }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void SnapshotInPartsComesWhenItEnds(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        var ready = new[]
        {
            Deliver(processor, NewOrder(3, 30, SnapshotBegin)),
            Deliver(processor, NewOrder(2, 20, 0)),
            false,
        };
        var receivedBeforeTheEnd = _received.Count;
        ready[2] = Deliver(processor, NewOrder(1, 10, SnapshotEnd));

        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.EqualTo(new[] { false, false, true }));
            Assert.That(receivedBeforeTheEnd, Is.Zero);
            Assert.That(_received, Has.Count.EqualTo(1));
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 30.0, 20.0, 10.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void SnapshotSnipEndsTheSnapshot(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(3, 30, SnapshotBegin));
        Deliver(processor, NewOrder(2, 20, SnapshotSnip));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 30.0, 20.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void SnapshotBeginAndEndInOneEventIsASnapshot(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 10.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void SnapshotEndWithoutBeginIsATransaction(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(1, 10, SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.False);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 10.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void PendingTransactionComesWhenItIsComplete(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);
        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        _received.Clear();

        var ready = new[]
        {
            Deliver(processor, NewOrder(1, 11, TxPending)),
            Deliver(processor, NewOrder(2, 12, TxPending)),
            false,
        };
        var receivedBeforeTheEnd = _received.Count;
        ready[2] = Deliver(processor, NewOrder(3, 13, 0));

        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.EqualTo(new[] { false, false, true }));
            Assert.That(receivedBeforeTheEnd, Is.Zero);
            Assert.That(_received, Has.Count.EqualTo(1));
            Assert.That(_received[0].IsSnapshot, Is.False);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 11.0, 12.0, 13.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void PendingSnapshotEndWaitsForTheTransaction(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(3, 30, SnapshotBegin));
        Deliver(processor, NewOrder(2, 20, SnapshotEnd | TxPending));
        var receivedBeforeTheEnd = _received.Count;
        Deliver(processor, NewOrder(1, 10, 0));

        Assert.Multiple(() =>
        {
            Assert.That(receivedBeforeTheEnd, Is.Zero);
            Assert.That(_received, Has.Count.EqualTo(1));
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 30.0, 20.0, 10.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void NewSnapshotDropsTheUnfinishedSnapshot(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(3, 30, SnapshotBegin));
        Deliver(processor, NewOrder(2, 20, 0));
        Deliver(processor, NewOrder(5, 50, SnapshotBegin));
        Deliver(processor, NewOrder(4, 40, SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 50.0, 40.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void NewSnapshotDropsThePendingTransaction(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);
        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        _received.Clear();

        Deliver(processor, NewOrder(1, 11, TxPending));
        Deliver(processor, NewOrder(5, 50, SnapshotBegin | SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(Sizes(0), Is.EqualTo(new[] { 50.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void SnapshotProcessingAppliesRemovalsAndUpdatesInTheSnapshot(
        bool isBatchProcessing,
        bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(
            processor,
            NewOrder(4, 40, SnapshotBegin),
            NewOrder(3, 30, 0),
            NewOrder(2, 20, 0),
            NewOrder(4, 41, 0),
            NewOrder(3, 30, RemoveEvent),
            NewOrder(2, 0, 0),
            NewOrder(9, 90, RemoveEvent),
            NewOrder(1, 10, SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);

            // Processing keeps the last event of an index at the place of its first, and drops the events with the
            // remove flag or without a size together with the earlier events of their index; plain notification
            // passes every event on.
            Assert.That(
                Sizes(0),
                Is.EqualTo(isSnapshotProcessing
                    ? new[] { 41.0, 10.0 }
                    : new[] { 40.0, 30.0, 20.0, 41.0, 30.0, 0.0, 90.0, 10.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void TransactionsOfOneBatchComeInOneCallWithBatchProcessing(
        bool isBatchProcessing,
        bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);
        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        _received.Clear();

        Deliver(processor, NewOrder(1, 11, 0), NewOrder(2, 12, TxPending), NewOrder(3, 13, 0));

        Assert.Multiple(() =>
        {
            Assert.That(_received.Select(r => r.IsSnapshot), Has.All.False);
            Assert.That(
                _received.Select(r => r.Events.Select(e => e.Size).ToArray()),
                Is.EqualTo(isBatchProcessing
                    ? new[] { new[] { 11.0, 12.0, 13.0 } }
                    : new[] { new[] { 11.0 }, new[] { 12.0, 13.0 } }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void BatchWithTheSnapshotOnlyCallsTheListenerOnce(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(processor, NewOrder(2, 20, SnapshotBegin), NewOrder(1, 10, SnapshotEnd));
        processor.ReceiveAllEventsInBatch();

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.That(_received[0].IsSnapshot, Is.True);
    }

    [TestCaseSource(nameof(Params))]
    public void ProcessorsOfTwoSourcesKeepTheirOwnState(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        // A model keeps one processor for each source and passes it the events of that source only.
        var first = NewProcessor(isBatchProcessing, isSnapshotProcessing);
        var second = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        Deliver(first, NewOrder(3, 30, SnapshotBegin));
        Deliver(second, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        Deliver(first, NewOrder(2, 20, 0));
        Deliver(second, NewOrder(1, 11, 0));
        Deliver(first, NewOrder(1, 15, SnapshotEnd));

        Assert.Multiple(() =>
        {
            Assert.That(_received.Select(r => r.IsSnapshot), Is.EqualTo(new[] { true, false, true }));
            Assert.That(Sizes(0), Is.EqualTo(new[] { 10.0 }));
            Assert.That(Sizes(1), Is.EqualTo(new[] { 11.0 }));
            Assert.That(Sizes(2), Is.EqualTo(new[] { 30.0, 20.0, 15.0 }));
        });
    }

    private static Order NewOrder(long index, double size, int eventFlags) =>
        new("TEST")
        {
            Index = index,
            EventSource = OrderSource.DEFAULT,
            Size = size,
            EventFlags = eventFlags,
            OrderSide = Side.Buy,
        };

    /// <summary>
    /// Passes the events to the processor as <see cref="AbstractTxModel{TE}"/> passes one batch.
    /// </summary>
    /// <returns>Whether a transaction or a snapshot is complete.</returns>
    private static bool Deliver(TxEventProcessor<Order> processor, params Order[] events)
    {
        var ready = false;
        foreach (var e in events)
        {
            ready |= processor.ProcessEvent(e);
        }

        if (ready)
        {
            processor.ReceiveAllEventsInBatch();
        }

        return ready;
    }

    private double[] Sizes(int call) =>
        _received[call].Events.Select(e => e.Size).ToArray();

    private TxEventProcessor<Order> NewProcessor(bool isBatchProcessing, bool isSnapshotProcessing) =>
        new(isBatchProcessing, isSnapshotProcessing, (events, isSnapshot) => _received.Add((events.ToList(), isSnapshot)));
}
