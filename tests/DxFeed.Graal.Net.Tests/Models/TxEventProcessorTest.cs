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
        // Keep what the listener gets as it is, without a copy.
        var kept = new List<(IEnumerable<Order> Events, bool IsSnapshot)>();
        var processor = new TxEventProcessor<Order>(
            isBatchProcessing,
            isSnapshotProcessing,
            (events, isSnapshot) => kept.Add((events, isSnapshot)));
        Deliver(processor, NewOrder(1, 10, SnapshotBegin | SnapshotEnd));
        Deliver(processor, NewOrder(2, 11, 0));
        Deliver(processor, NewOrder(3, 12, 0), NewOrder(4, 13, 0));

        Assert.Multiple(() =>
        {
            // Without batch processing the last two transactions come in two calls.
            Assert.That(kept, Has.Count.EqualTo(isBatchProcessing ? 3 : 4));
            Assert.That(kept[0].IsSnapshot, Is.True);
            Assert.That(kept.Skip(1).Select(r => r.IsSnapshot), Has.All.False);
            Assert.That(kept[0].Events.Select(e => e.Size), Is.EqualTo(new[] { 10.0 }));
            Assert.That(kept[1].Events.Select(e => e.Size), Is.EqualTo(new[] { 11.0 }));
            Assert.That(kept.Skip(2).SelectMany(r => r.Events).Select(e => e.Size), Is.EqualTo(new[] { 12.0, 13.0 }));
        });
    }

    [Test]
    public void ProcessedSnapshotKeepsTheOrderOfTheFirstArrival()
    {
        var processor = NewProcessor(false, true);
        Deliver(
            processor,
            NewOrder(1, 10, SnapshotBegin),
            NewOrder(2, 20, 0),
            NewOrder(3, 30, 0),
            NewOrder(2, 21, 0), // replaced in place
            NewOrder(1, 0, 0), // no size: removed
            NewOrder(4, 40, RemoveEvent),
            NewOrder(1, 11, SnapshotEnd)); // added again: at the end
        Assert.That(_received.Single().Events.Select(e => (e.Index, e.Size)), Is.EqualTo(new[] { (2L, 21.0), (3L, 30.0), (1L, 11.0) }));
    }

    [Test]
    public void ProcessedSnapshotMatchesAnOrderedDictionary([Values(0, 1, 2)] int seed)
    {
        // The order of the processed snapshot is the order of the OrderedDictionary the processor used before.
        var random = new Random(seed);
        var processor = NewProcessor(true, true);
        for (var step = 0; step < 200; step++)
        {
            var size = random.Next(1, 300);
            var range = random.Next(2) == 0 ? 20 : 2000;
            var snapshot = new List<Order>();
            var reference = new System.Collections.Specialized.OrderedDictionary();
            for (var i = 0; i < size; i++)
            {
                var index = (long)random.Next(range);
                var remove = random.Next(4) == 0;
                var flags = (i == 0 ? SnapshotBegin : 0) | (i == size - 1 ? SnapshotEnd : 0) |
                            (remove && random.Next(2) == 0 ? RemoveEvent : 0);
                var order = NewOrder(index, remove && (flags & RemoveEvent) == 0 ? 0 : i + 1, flags);
                snapshot.Add(order);
                if (remove)
                {
                    reference.Remove(index);
                }
                else
                {
                    reference[index] = order.Size;
                }
            }

            _received.Clear();
            Deliver(processor, snapshot.ToArray());
            var expected = reference.Keys.Cast<long>().Zip(reference.Values.Cast<double>(), (index, value) => (index, value));
            Assert.That(_received.Single().Events.Select(e => (e.Index, e.Size)), Is.EqualTo(expected), $"step {step}");
        }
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
