// <copyright file="IndexedEventModelBatchTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;
using static DxFeed.Graal.Net.Events.EventFlags;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// The indexed event model fed with batches of events directly, without a feed: large snapshots and transactions,
/// the size limit, two sources, and random streams of events against a reference that applies the events one by one
/// into sorted dictionaries, as the model did before its storage was changed.
/// </summary>
[TestFixture]
public class IndexedEventModelBatchTest
{
    private const string Symbol = "BATCH-TEST";
    private static readonly int OtherSourceId = OrderSource.NTV.Id;

    private IndexedEventModel<Order> _model = null!;
    private List<IReadOnlyList<Order>> _changes = null!;

    [SetUp]
    public void SetUp()
    {
        _model = new IndexedEventModel<Order> { Symbol = Symbol };
        _changes = new List<IReadOnlyList<Order>>();
        _model.EventsChanged += (_, e) => _changes.Add(e.Events);
    }

    [TearDown]
    public void TearDown() =>
        _model.Dispose();

    [Test]
    public void TestSnapshotLargerThanTheSizeLimitKeepsTheLastEvents()
    {
        _model.SizeLimit = 10;
        _model.ProcessEvents(Snapshot(Enumerable.Range(1, 1000).Reverse()));
        Assert.Multiple(() =>
        {
            Assert.That(_changes, Has.Count.EqualTo(1));
            Assert.That(_model.GetEvents().Select(e => e.Index), Is.EqualTo(Enumerable.Range(991, 10).Select(i => (long)i)));
        });
    }

    [Test]
    public void TestSnapshotInParts()
    {
        var snapshot = Snapshot(Enumerable.Range(1, 100).Reverse());
        _model.ProcessEvents(snapshot.Take(40));
        _model.ProcessEvents(snapshot.Skip(40).Take(40));
        Assert.That(_changes, Is.Empty, "the snapshot is held back until it ends");
        _model.ProcessEvents(snapshot.Skip(80));
        Assert.Multiple(() =>
        {
            Assert.That(_changes, Has.Count.EqualTo(1));
            Assert.That(_model.GetEvents().Select(e => e.Index), Is.EqualTo(Enumerable.Range(1, 100).Select(i => (long)i)));
            Assert.That(_model.GetEvents().Select(e => e.EventFlags), Is.All.Zero);
        });
    }

    [Test]
    public void TestTransactionOfRemovalsAndUpdates()
    {
        _model.ProcessEvents(Snapshot(Enumerable.Range(1, 100)));
        var tx = new List<Order>();
        for (var i = 1; i <= 100; i += 2)
        {
            tx.Add(NewOrder(i, -i, TxPending | RemoveEvent)); // remove the odd indexes
        }

        tx.Add(NewOrder(1000, 1000, TxPending));
        tx.Add(NewOrder(2, -2, 0)); // the transaction ends with an update
        _model.ProcessEvents(tx);
        var expected = Enumerable.Range(1, 50).Select(i => 2L * i).Concat(new[] { 1000L }).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(_changes, Has.Count.EqualTo(2));
            Assert.That(_model.GetEvents().Select(e => e.Index), Is.EqualTo(expected));
            Assert.That(_model.GetEvents()[0].Price, Is.EqualTo(-2));
        });
    }

    [Test]
    public void TestTwoSourcesAreOrderedBySourceThenIndex()
    {
        // One batch with the snapshots of both sources interleaved; each source has its own snapshot flags.
        var events = new List<Order>();
        for (var i = 50; i > 0; i--)
        {
            var flags = i == 50 ? SnapshotBegin : i == 1 ? SnapshotEnd : 0;
            events.Add(NewOrder(Index(OtherSourceId, i), i, flags));
            events.Add(NewOrder(Index(0, i), i, flags));
        }

        _model.ProcessEvents(events);
        var list = _model.GetEvents();
        Assert.Multiple(() =>
        {
            Assert.That(list, Has.Count.EqualTo(100));
            Assert.That(list.Take(50).Select(e => e.EventSource.Id), Is.All.EqualTo(0));
            Assert.That(list.Skip(50).Select(e => e.EventSource.Id), Is.All.EqualTo(OtherSourceId));
            Assert.That(list.Select(e => e.Index), Is.Ordered);
        });
    }

    [Test]
    public void TestRandomStreamsAgainstTheReference([Values(0, 1, 2, 3, 4, 5, 6, 7)] int seed)
    {
        var random = new Random(seed);
        var reference = new ReferenceModel();
        var sizeLimit = new[] { int.MaxValue, 7, 40 }[seed % 3];
        _model.SizeLimit = sizeLimit;
        reference.SizeLimit = sizeLimit;
        var price = 0;
        for (var step = 0; step < 1500; step++)
        {
            var specs = RandomBatch(random, ref price);
            var changed = reference.Process(specs.Select(NewOrder));
            _changes.Clear();
            _model.ProcessEvents(specs.Select(NewOrder).ToList());

            var expected = reference.Events().Select(e => (e.Index, e.Price)).ToList();
            Assert.That(_changes, Has.Count.EqualTo(changed ? 1 : 0), $"the change at step {step}");
            Assert.That(_model.GetEvents().Select(e => (e.Index, e.Price)), Is.EqualTo(expected), $"step {step}");
            if (changed)
            {
                Assert.That(_changes[0].Select(e => (e.Index, e.Price)), Is.EqualTo(expected), $"the handler at step {step}");
            }
        }
    }

    private static List<(long Index, int Price, int Flags)> RandomBatch(Random random, ref int price)
    {
        var batch = new List<(long Index, int Price, int Flags)>();
        var size = random.Next(5) == 0 ? random.Next(20, 120) : random.Next(1, 10);
        var range = random.Next(2) == 0 ? 30 : 3000;
        for (var i = 0; i < size; i++)
        {
            var source = random.Next(4) == 0 ? OtherSourceId : 0;
            var flags = 0;
            var roll = random.Next(100);
            flags |= roll < 3 ? SnapshotBegin : 0;
            flags |= roll is >= 3 and < 6 ? SnapshotEnd : 0;
            flags |= roll == 6 ? SnapshotSnip : 0;
            flags |= random.Next(100) < 25 ? TxPending : 0;
            flags |= random.Next(100) < 25 ? RemoveEvent : 0;
            batch.Add((Index(source, random.Next(range)), ++price, flags));
        }

        return batch;
    }

    private static long Index(int sourceId, long index) =>
        ((long)sourceId << 32) | index;

    private static List<Order> Snapshot(IEnumerable<int> indexes) =>
        Snapshot(indexes.Select(i => NewOrder(i, i, 0)));

    private static List<Order> Snapshot(IEnumerable<Order> events)
    {
        var snapshot = events.ToList();
        snapshot[0].EventFlags |= SnapshotBegin;
        snapshot[snapshot.Count - 1].EventFlags |= SnapshotEnd;
        return snapshot;
    }

    private static Order NewOrder((long Index, int Price, int Flags) spec) =>
        NewOrder(spec.Index, spec.Price, spec.Flags);

    private static Order NewOrder(long index, double price, int eventFlags) =>
        new(Symbol) { Index = index, Price = price, Size = 1, EventFlags = eventFlags };

    /// <summary>
    /// The model as it was before its storage changed: the events of each source in a sorted dictionary, applied one
    /// by one, and the size limit enforced by removing the first event one at a time.
    /// </summary>
    private sealed class ReferenceModel
    {
        private readonly SortedDictionary<int, ReferenceSource> _sources = new();

        public int SizeLimit { get; set; } = int.MaxValue;

        public bool Process(IEnumerable<Order> events)
        {
            var changed = false;
            foreach (var e in events)
            {
                var sourceId = e.EventSource.Id;
                if (!_sources.TryGetValue(sourceId, out var source))
                {
                    source = new ReferenceSource();
                    _sources.Add(sourceId, source);
                }

                changed |= source.Process(e);
            }

            var excess = _sources.Values.Sum(s => s.Entries.Count) - SizeLimit;
            if (excess <= 0)
            {
                return changed;
            }

            foreach (var source in _sources.Values)
            {
                while (excess > 0 && source.Entries.Count > 0)
                {
                    source.Entries.Remove(source.Entries.Keys.First());
                    excess--;
                }
            }

            return true;
        }

        public List<Order> Events() =>
            _sources.Values.SelectMany(s => s.Entries.Values).ToList();
    }

    private sealed class ReferenceSource
    {
        private readonly List<Order> _pending = new();
        private bool _snapshotPart;
        private bool _snapshotFull;

        public SortedDictionary<long, Order> Entries { get; } = new();

        public bool Process(Order e)
        {
            var flags = e.EventFlags;
            if ((flags & SnapshotBegin) != 0)
            {
                _snapshotPart = true;
                _snapshotFull = false;
                _pending.Clear();
            }

            if (_snapshotPart && (flags & (SnapshotEnd | SnapshotSnip)) != 0)
            {
                _snapshotPart = false;
                _snapshotFull = true;
            }

            if ((flags & TxPending) != 0 || _snapshotPart)
            {
                _pending.Add(e);
                return false;
            }

            var changed = false;
            if (_snapshotFull)
            {
                changed = Entries.Count > 0;
                Entries.Clear();
                _snapshotFull = false;
            }

            foreach (var pending in _pending)
            {
                changed |= Apply(pending);
            }

            _pending.Clear();
            return Apply(e) | changed;
        }

        private bool Apply(Order e)
        {
            if ((e.EventFlags & RemoveEvent) != 0)
            {
                return Entries.Remove(e.Index);
            }

            e.EventFlags = 0;
            Entries[e.Index] = e;
            return true;
        }
    }
}
