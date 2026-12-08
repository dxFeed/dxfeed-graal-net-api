// <copyright file="TxEventProcessorTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;
using static DxFeed.Graal.Net.Events.EventFlags;

namespace DxFeed.Graal.Net.Tests.Models;

[TestFixture]
public class TxEventProcessorTest
{
    private readonly List<(List<Order> Events, bool IsSnapshot)> _received = new();
    private int _throwsLeft;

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
    public void SetUp()
    {
        _received.Clear();
        _throwsLeft = 0;
    }

    [TestCaseSource(nameof(Params))]
    public void TransactionAfterListenerThrowsHoldsOnlyItsOwnEvents(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);
        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        _received.Clear();

        _throwsLeft = 1;
        Assert.Throws<InvalidOperationException>(() => Deliver(processor, NewOrder(1, 11, 0)));

        Deliver(processor, NewOrder(2, 12, 0));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.False);
            Assert.That(_received[0].Events.Select(e => e.Size), Is.EqualTo(new[] { 12.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void TransactionAfterSnapshotListenerThrowsIsNotASnapshot(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        _throwsLeft = 1;
        Assert.Throws<InvalidOperationException>(() =>
            Deliver(processor, NewOrder(1, 10, SnapshotBegin), NewOrder(0, 11, SnapshotEnd)));

        Deliver(processor, NewOrder(2, 12, 0));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.False);
            Assert.That(_received[0].Events.Select(e => e.Size), Is.EqualTo(new[] { 12.0 }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void SnapshotAfterSnapshotListenerThrowsHoldsOnlyItsOwnEvents(
        bool isBatchProcessing,
        bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);

        _throwsLeft = 1;
        Assert.Throws<InvalidOperationException>(() =>
            Deliver(processor, NewOrder(1, 10, SnapshotBegin), NewOrder(0, 11, SnapshotEnd)));

        Deliver(processor, NewOrder(2, 12, SnapshotBegin | SnapshotEnd));

        Assert.That(_received, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(_received[0].IsSnapshot, Is.True);
            Assert.That(_received[0].Events.Select(e => e.Index), Is.EqualTo(new[] { 2L }));
        });
    }

    [TestCaseSource(nameof(Params))]
    public void ListenerGetsEventsThatTheProcessorDoesNotChangeLater(bool isBatchProcessing, bool isSnapshotProcessing)
    {
        var processor = NewProcessor(isBatchProcessing, isSnapshotProcessing);
        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        Deliver(processor, NewOrder(2, 11, 0));

        Assert.Multiple(() =>
        {
            Assert.That(_received.Select(r => r.IsSnapshot), Is.EqualTo(new[] { true, false }));
            Assert.That(_received[0].Events.Select(e => e.Size), Is.EqualTo(new[] { 10.0 }));
            Assert.That(_received[1].Events.Select(e => e.Size), Is.EqualTo(new[] { 11.0 }));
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
    private static void Deliver(TxEventProcessor<Order> processor, params Order[] events)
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
    }

    private TxEventProcessor<Order> NewProcessor(bool isBatchProcessing, bool isSnapshotProcessing) =>
        new(isBatchProcessing, isSnapshotProcessing, (events, isSnapshot) =>
        {
            // Keep a copy: the listener of a model copies the events before it calls the application.
            var copy = events.ToList();
            if (_throwsLeft > 0)
            {
                --_throwsLeft;
                throw new InvalidOperationException("listener");
            }

            _received.Add((copy, isSnapshot));
        });
}
