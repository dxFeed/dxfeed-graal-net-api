// <copyright file="IndexedEventModelBenchmarks.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using BenchmarkDotNet.Attributes;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;

namespace DxFeed.Graal.Net.Benchmarks;

/// <summary>
/// The order of the indexes of the events of a snapshot.
/// </summary>
public enum IndexOrder
{
    /// <summary>Increasing indexes: each event goes to the end of the list.</summary>
    Ascending,

    /// <summary>Decreasing indexes, as the feed sends a time series: each event goes to the front of the list.</summary>
    Descending,

    /// <summary>Indexes in a random order, as the orders of a book.</summary>
    Random,
}

/// <summary>
/// The place of an update in the list of the model.
/// </summary>
public enum ListPosition
{
    /// <summary>Before the first event.</summary>
    Front,

    /// <summary>In the middle.</summary>
    Middle,

    /// <summary>After the last event.</summary>
    End,
}

/// <summary>
/// A complete snapshot of orders applied in one batch, as the feed delivers it, to a model that holds the previous
/// snapshot of the same size.
/// </summary>
[MemoryDiagnoser]
public class IndexedEventModelSnapshotBenchmark
{
    private IndexedEventModel<Order> _model = null!;
    private Order[] _snapshot = null!;

    /// <summary>Gets or sets the number of orders of the snapshot.</summary>
    [Params(1_000, 10_000, 100_000)]
    public int Size { get; set; }

    /// <summary>Gets or sets the order of the indexes in the snapshot.</summary>
    [Params(IndexOrder.Ascending, IndexOrder.Descending, IndexOrder.Random)]
    public IndexOrder Order { get; set; }

    /// <summary>Creates the model and the orders.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _model = new IndexedEventModel<Order> { Symbol = ModelEvents.Symbol };
        _snapshot = ModelEvents.Orders(ModelEvents.Indexes(Size, Order));
        Snapshot();
    }

    /// <summary>Disposes the model.</summary>
    [GlobalCleanup]
    public void Cleanup() =>
        _model.Dispose();

    /// <summary>Applies the snapshot.</summary>
    /// <returns>The number of events of the model.</returns>
    [Benchmark]
    public int Snapshot()
    {
        ModelEvents.MarkSnapshot(_snapshot);
        _model.ProcessEvents(_snapshot);
        return _model.Count;
    }
}

/// <summary>
/// A complete snapshot of orders applied in one batch to a model with a size limit far below the size of the
/// snapshot: the model keeps the last events.
/// </summary>
[MemoryDiagnoser]
public class IndexedEventModelSizeLimitBenchmark
{
    private IndexedEventModel<Order> _model = null!;
    private Order[] _snapshot = null!;

    /// <summary>Gets or sets the number of orders of the snapshot.</summary>
    [Params(10_000, 100_000)]
    public int Size { get; set; }

    /// <summary>Creates the model, with the size limit of 1 000 events, and the orders.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _model = new IndexedEventModel<Order> { Symbol = ModelEvents.Symbol, SizeLimit = 1_000 };
        _snapshot = ModelEvents.Orders(ModelEvents.Indexes(Size, IndexOrder.Descending));
        SnapshotOverLimit();
    }

    /// <summary>Disposes the model.</summary>
    [GlobalCleanup]
    public void Cleanup() =>
        _model.Dispose();

    /// <summary>Applies the snapshot.</summary>
    /// <returns>The number of events of the model.</returns>
    [Benchmark]
    public int SnapshotOverLimit()
    {
        ModelEvents.MarkSnapshot(_snapshot);
        _model.ProcessEvents(_snapshot);
        return _model.Count;
    }
}

/// <summary>
/// Single updates, one event per batch, on a model of 10 000 orders, with and without an
/// <see cref="AbstractIndexedEventModel{TE}.EventsChanged"/> handler. The time is per update.
/// </summary>
[MemoryDiagnoser]
public class IndexedEventModelUpdateBenchmark
{
    private const int BookSize = 10_000;
    private const int Updates = 1_000;
    private const long FirstIndex = 1_000_000;

    private readonly Order[] _batch = new Order[1];
    private IndexedEventModel<Order> _model = null!;
    private Order _order = null!;
    private long _newIndex;
    private long _existingIndex;
    private int _sink;

    /// <summary>Gets or sets a value indicating whether the model has an EventsChanged handler.</summary>
    [Params(false, true)]
    public bool Listener { get; set; }

    /// <summary>Gets or sets the place of the updates in the list.</summary>
    [Params(ListPosition.Front, ListPosition.Middle, ListPosition.End)]
    public ListPosition Position { get; set; }

    /// <summary>Creates the model with a snapshot of even indexes and picks the indexes of the updates.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _model = new IndexedEventModel<Order> { Symbol = ModelEvents.Symbol };
        var indexes = new long[BookSize];
        for (var i = 0; i < BookSize; i++)
        {
            indexes[i] = FirstIndex + (2L * i);
        }

        var snapshot = ModelEvents.Orders(indexes);
        ModelEvents.MarkSnapshot(snapshot);
        _model.ProcessEvents(snapshot);
        if (Listener)
        {
            _model.EventsChanged += (_, e) => _sink += e.Events.Count;
        }

        (_newIndex, _existingIndex) = Position switch
        {
            ListPosition.Front => (1L, FirstIndex),
            ListPosition.Middle => (FirstIndex + BookSize + 1, FirstIndex + BookSize),
            _ => (FirstIndex + (2L * BookSize), FirstIndex + (2L * (BookSize - 1))),
        };
        _order = ModelEvents.Orders(new[] { 0L })[0];
    }

    /// <summary>Disposes the model.</summary>
    [GlobalCleanup]
    public void Cleanup() =>
        _model.Dispose();

    /// <summary>Inserts an order and removes it: two batches of one event each; the time is per batch.</summary>
    /// <returns>The number of events of the model.</returns>
    [Benchmark(OperationsPerInvoke = 2 * Updates)]
    public int InsertAndRemove()
    {
        for (var i = 0; i < Updates; i++)
        {
            Apply(_newIndex, 0);
            Apply(_newIndex, EventFlags.RemoveEvent);
        }

        return _model.Count + _sink;
    }

    /// <summary>Replaces an order with the same index: one batch of one event.</summary>
    /// <returns>The number of events of the model.</returns>
    [Benchmark(OperationsPerInvoke = Updates)]
    public int Replace()
    {
        for (var i = 0; i < Updates; i++)
        {
            Apply(_existingIndex, 0);
        }

        return _model.Count + _sink;
    }

    private void Apply(long index, int eventFlags)
    {
        _order.Index = index;
        _order.EventFlags = eventFlags;
        _batch[0] = _order;
        _model.ProcessEvents(_batch);
    }
}

/// <summary>
/// The orders of the benchmarks.
/// </summary>
internal static class ModelEvents
{
    public const string Symbol = "BENCH";

    public static long[] Indexes(int size, IndexOrder order)
    {
        var indexes = new long[size];
        for (var i = 0; i < size; i++)
        {
            indexes[i] = order == IndexOrder.Descending ? size - i : i + 1;
        }

        if (order == IndexOrder.Random)
        {
            var random = new Random(12345);
            for (var i = size - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (indexes[i], indexes[j]) = (indexes[j], indexes[i]);
            }
        }

        return indexes;
    }

    public static Order[] Orders(long[] indexes)
    {
        var orders = new Order[indexes.Length];
        for (var i = 0; i < indexes.Length; i++)
        {
            orders[i] = new Order(Symbol) { Index = indexes[i], Price = 100 + (indexes[i] % 100), Size = 1 };
        }

        return orders;
    }

    // The model clears the flags of the events it keeps; set the snapshot flags again before each run.
    public static void MarkSnapshot(Order[] snapshot)
    {
        foreach (var order in snapshot)
        {
            order.EventFlags = 0;
        }

        snapshot[0].EventFlags |= EventFlags.SnapshotBegin;
        snapshot[snapshot.Length - 1].EventFlags |= EventFlags.SnapshotEnd;
    }
}
