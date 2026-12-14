// <copyright file="IndexedEventListTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;
using static DxFeed.Graal.Net.Events.EventFlags;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// The storage of the events of one source of the indexed event models, against a sorted dictionary that applies the
/// events one by one, as the models did before.
/// </summary>
[TestFixture]
public class IndexedEventListTest
{
    [Test]
    public void TestSingleEvents()
    {
        var list = new IndexedEventList<Order>();
        Assert.Multiple(() =>
        {
            Assert.That(list.Apply(NewOrder(5, 1)), Is.True);
            Assert.That(list.Apply(NewOrder(1, 2)), Is.True);
            Assert.That(list.Apply(NewOrder(9, 3)), Is.True);
            Assert.That(list.Apply(NewOrder(5, 4)), Is.True, "a replacement is a change");
            Assert.That(list.Apply(NewOrder(7, 5, RemoveEvent)), Is.False, "a removal of a missing event");
            Assert.That(list.Apply(NewOrder(1, 6, RemoveEvent)), Is.True);
            Assert.That(Prices(list), Is.EqualTo(new[] { 4.0, 3.0 }));
        });
    }

    [Test]
    public void TestRemoveFirst()
    {
        var list = new IndexedEventList<Order>();
        list.ApplyAll(Enumerable.Range(0, 100).Select(i => NewOrder(100 - i, i)).ToList(), false);
        list.RemoveFirst(0);
        Assert.That(list.Count, Is.EqualTo(100));
        list.RemoveFirst(95);
        Assert.That(Prices(list), Is.EqualTo(new[] { 4.0, 3.0, 2.0, 1.0, 0.0 }));
        list.RemoveFirst(5);
        Assert.That(list.Count, Is.Zero);
        Assert.That(list.Apply(NewOrder(1, 7)), Is.True);
        Assert.That(Prices(list), Is.EqualTo(new[] { 7.0 }));
    }

    [Test]
    public void TestLargeBatchOfRemovalsOfMissingEventsChangesNothing()
    {
        var list = new IndexedEventList<Order>();
        list.Apply(NewOrder(1000, 1));
        var removals = Enumerable.Range(0, 3 * IndexedEventList<Order>.MergeThreshold)
            .Select(i => NewOrder(i, i, RemoveEvent)).ToList();
        Assert.That(list.ApplyAll(removals, false), Is.False);
        Assert.That(Prices(list), Is.EqualTo(new[] { 1.0 }));
    }

    [Test]
    public void TestAnEventStoredAndRemovedInOneBatchIsAChange()
    {
        var list = new IndexedEventList<Order>();
        var batch = new List<Order> { NewOrder(1, 1) };
        batch.AddRange(Enumerable.Range(0, IndexedEventList<Order>.MergeThreshold).Select(i => NewOrder(1, i, RemoveEvent)));
        Assert.That(list.ApplyAll(batch, false), Is.True);
        Assert.That(list.Count, Is.Zero);
    }

    [Test]
    public void TestReplaceOfAnEmptyListWithRemovalsOnlyChangesNothing()
    {
        var list = new IndexedEventList<Order>();
        var removals = Enumerable.Range(0, 2 * IndexedEventList<Order>.MergeThreshold)
            .Select(i => NewOrder(i, i, RemoveEvent)).ToList();
        Assert.That(list.ApplyAll(removals, true), Is.False);
    }

    [Test]
    public void TestStoredEventsHaveNoFlags()
    {
        var list = new IndexedEventList<Order>();
        var batch = Enumerable.Range(0, 2 * IndexedEventList<Order>.MergeThreshold)
            .Select(i => NewOrder(i % 7, i, TxPending | SnapshotBegin)).ToList();
        batch.Add(NewOrder(3, 100, RemoveEvent | TxPending));
        list.ApplyAll(batch, false);
        Assert.Multiple(() =>
        {
            Assert.That(Events(list).Select(e => e.EventFlags), Is.All.Zero);
            Assert.That(batch.Take(batch.Count - 1).Select(e => e.EventFlags), Is.All.Zero, "the replaced ones too");
            Assert.That(batch[batch.Count - 1].EventFlags, Is.EqualTo(RemoveEvent | TxPending), "a removal keeps its flags");
        });
    }

    [Test]
    public void TestRandomBatchesAgainstEventByEventApplication([Values(0, 1, 2, 3, 4)] int seed)
    {
        var random = new Random(seed);
        var list = new IndexedEventList<Order>();
        var reference = new SortedDictionary<long, Order>();
        var price = 0;
        for (var step = 0; step < 2000; step++)
        {
            // Small batches go event by event, large ones are merged; a narrow range of indexes makes duplicates.
            var size = random.Next(4) == 0 ? random.Next(IndexedEventList<Order>.MergeThreshold, 200) : random.Next(1, 20);
            var range = random.Next(2) == 0 ? 50 : 5000;
            var replace = random.Next(10) == 0;
            var specs = new List<(long Index, int Price, bool Remove)>();
            for (var i = 0; i < size; i++)
            {
                specs.Add((random.Next(range), ++price, random.Next(3) == 0));
            }

            var batch = specs.Select(s => NewOrder(s.Index, s.Price, s.Remove ? RemoveEvent : TxPending)).ToList();
            var expectedChanged = ApplyEventByEvent(reference, specs, replace);
            var changed = list.ApplyAll(batch, replace);

            Assert.That(changed, Is.EqualTo(expectedChanged), $"changed at step {step}");
            Assert.That(Events(list).Select(e => (e.Index, e.Price)), Is.EqualTo(reference.Values.Select(e => (e.Index, e.Price))), $"step {step}");
            if (random.Next(20) == 0)
            {
                var count = random.Next(list.Count + 1);
                list.RemoveFirst(count);
                foreach (var key in reference.Keys.Take(count).ToList())
                {
                    reference.Remove(key);
                }
            }
        }
    }

    private static bool ApplyEventByEvent(SortedDictionary<long, Order> reference, List<(long Index, int Price, bool Remove)> specs, bool replace)
    {
        var changed = false;
        if (replace)
        {
            changed = reference.Count > 0;
            reference.Clear();
        }

        foreach (var (index, price, remove) in specs)
        {
            if (remove)
            {
                changed |= reference.Remove(index);
            }
            else
            {
                reference[index] = NewOrder(index, price);
                changed = true;
            }
        }

        return changed;
    }

    private static List<Order> Events(IndexedEventList<Order> list)
    {
        var events = new List<Order>();
        list.CopyTo(events);
        return events;
    }

    private static double[] Prices(IndexedEventList<Order> list) =>
        Events(list).Select(e => e.Price).ToArray();

    private static Order NewOrder(long index, double price, int eventFlags = 0) =>
        new("LIST-TEST") { Index = index, Price = price, Size = 1, EventFlags = eventFlags };
}
