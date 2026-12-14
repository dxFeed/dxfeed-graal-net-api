// <copyright file="CandleSymbolsBenchmark.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using BenchmarkDotNet.Attributes;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Benchmarks;

/// <summary>
/// The mapping of a batch of native candles whose symbols take turns, as a subscription to several candle symbols
/// receives them: one symbol, a hundred, and as many as the events, more than the library keeps parsed; per event.
/// </summary>
[MemoryDiagnoser]
public unsafe class CandleSymbolsFromNativeBenchmark
{
    // More than the candle symbols the library keeps parsed.
    private const int BatchSize = 10000;

    private ListNative<EventTypeNative>* _batch;

    /// <summary>Gets or sets the number of symbols that take turns in the batch.</summary>
    [Params(1, 100, BatchSize)]
    public int Symbols { get; set; }

    /// <summary>Puts a batch of candles into native memory.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var events = new IEventType[BatchSize];
        for (var i = 0; i < events.Length; ++i)
        {
            events[i] = new Candle(CandleSymbol.ValueOf($"S{i % Symbols}{{=5m}}")) { Close = i };
        }

        _batch = EventMapper.ToNative(events);
    }

    /// <summary>Frees the native batch.</summary>
    [GlobalCleanup]
    public void Cleanup() => EventMapper.Release(_batch);

    /// <summary>Maps the batch.</summary>
    /// <returns>The number of events.</returns>
    [Benchmark(OperationsPerInvoke = BatchSize)]
    public int FromNative() => EventMapper.FromNative(_batch).Count;
}
