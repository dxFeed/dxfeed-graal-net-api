// <copyright file="TxEventProcessorBenchmark.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using BenchmarkDotNet.Attributes;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;

namespace DxFeed.Graal.Net.Benchmarks;

/// <summary>
/// A complete snapshot of orders through the transaction processor of the transaction models with the processing
/// of snapshots on (the snapshot is reduced to one event per index before it reaches the listener).
/// </summary>
[MemoryDiagnoser]
public class TxEventProcessorSnapshotBenchmark
{
    private TxEventProcessor<Order> _processor = null!;
    private Order[] _snapshot = null!;
    private int _sink;

    /// <summary>Gets or sets the number of orders of the snapshot.</summary>
    [Params(1_000, 10_000, 100_000)]
    public int Size { get; set; }

    /// <summary>Creates the processor and the orders, in a random order of indexes.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _processor = new TxEventProcessor<Order>(true, true, (events, _) =>
        {
            foreach (var unused in events)
            {
                _sink++;
            }
        });
        _snapshot = ModelEvents.Orders(ModelEvents.Indexes(Size, IndexOrder.Random));
    }

    /// <summary>Processes the snapshot.</summary>
    /// <returns>The number of events the listener received so far.</returns>
    [Benchmark]
    public int ProcessSnapshot()
    {
        ModelEvents.MarkSnapshot(_snapshot);
        foreach (var order in _snapshot)
        {
            _processor.ProcessEvent(order);
        }

        _processor.ReceiveAllEventsInBatch();
        return _sink;
    }
}
