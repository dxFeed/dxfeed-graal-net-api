// <copyright file="EventMapperBenchmarks.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using BenchmarkDotNet.Attributes;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Events.Options;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Benchmarks;

/// <summary>The events of the mapper benchmarks.</summary>
public enum MappedEvent
{
    /// <summary>A quote: no strings but the symbol.</summary>
    Quote,

    /// <summary>A time and sale: the symbol and three more strings.</summary>
    TimeAndSale,

    /// <summary>An order: the symbol, the market maker and the source.</summary>
    Order,

    /// <summary>A candle: a symbol with attributes.</summary>
    Candle,

    /// <summary>The greeks of an option: doubles only.</summary>
    Greeks,
}

/// <summary>
/// The mapping of one batch of native events to managed ones, as a subscription receives them; the time and the
/// allocations are per event.
/// </summary>
[MemoryDiagnoser]
public unsafe class EventMapperFromNativeBenchmark
{
    private ListNative<EventTypeNative>* _batch;

    /// <summary>Gets or sets the event of the batch.</summary>
    [Params(MappedEvent.Quote, MappedEvent.TimeAndSale, MappedEvent.Order, MappedEvent.Candle, MappedEvent.Greeks)]
    public MappedEvent Event { get; set; }

    /// <summary>Puts a batch of events into native memory.</summary>
    [GlobalSetup]
    public void Setup() => _batch = EventMapper.ToNative(MapperEvents.Batch(Event));

    /// <summary>Frees the native batch.</summary>
    [GlobalCleanup]
    public void Cleanup() => EventMapper.Release(_batch);

    /// <summary>Maps the batch.</summary>
    /// <returns>The number of events.</returns>
    [Benchmark(OperationsPerInvoke = MapperEvents.BatchSize)]
    public int FromNative() => EventMapper.FromNative(_batch).Count;
}

/// <summary>
/// The mapping of one batch of managed events to native ones and its release, as a publisher sends them; the time and
/// the allocations are per event.
/// </summary>
[MemoryDiagnoser]
public unsafe class EventMapperToNativeBenchmark
{
    private IEventType[] _batch = Array.Empty<IEventType>();

    /// <summary>Gets or sets the event of the batch.</summary>
    [Params(MappedEvent.Quote, MappedEvent.TimeAndSale, MappedEvent.Order, MappedEvent.Candle, MappedEvent.Greeks)]
    public MappedEvent Event { get; set; }

    /// <summary>Creates the batch.</summary>
    [GlobalSetup]
    public void Setup() => _batch = MapperEvents.Batch(Event);

    /// <summary>Maps the batch and frees the native memory.</summary>
    [Benchmark(OperationsPerInvoke = MapperEvents.BatchSize)]
    public void ToNativeAndRelease() => EventMapper.Release(EventMapper.ToNative(_batch));
}

/// <summary>The batches of the mapper benchmarks.</summary>
internal static class MapperEvents
{
    /// <summary>The number of events in a batch.</summary>
    public const int BatchSize = 1000;

    /// <summary>Creates a batch of events of one type with typical field values.</summary>
    /// <param name="mappedEvent">The type of the events.</param>
    /// <returns>The events.</returns>
    public static IEventType[] Batch(MappedEvent mappedEvent)
    {
        var events = new IEventType[BatchSize];
        for (var i = 0; i < events.Length; ++i)
        {
            events[i] = New(mappedEvent, i);
        }

        return events;
    }

    private static IEventType New(MappedEvent mappedEvent, int i) => mappedEvent switch
    {
        MappedEvent.Quote => new Quote("AAPL")
        {
            BidPrice = 100 + i, AskPrice = 101 + i, BidSize = 10, AskSize = 20,
            BidExchangeCode = 'Q', AskExchangeCode = 'Q',
        },
        MappedEvent.TimeAndSale => new TimeAndSale("AAPL")
        {
            Price = 100 + i, Size = 10, ExchangeCode = 'Q', ExchangeSaleConditions = "@TI",
            Buyer = "BUYER01", Seller = "SELLER01",
        },
        MappedEvent.Order => new Order("AAPL")
        {
            Index = i, OrderSide = Side.Buy, Price = 100 + i, Size = 10, ExchangeCode = 'Q',
            EventSource = OrderSource.NTV, MarketMaker = "NSDQ",
        },
        MappedEvent.Candle => new Candle(CandleSymbol.ValueOf("AAPL{=5m}"))
        {
            Time = 1796040000000L + (i * 300_000L), Open = 100, High = 102, Low = 99, Close = 101, Volume = 1000,
        },
        MappedEvent.Greeks => new Greeks("AAPL")
        {
            Index = i, Price = 10.25, Volatility = 0.35, Delta = 0.5, Gamma = 0.05, Theta = -0.01, Rho = 0.02,
            Vega = 0.15,
        },
        _ => throw new ArgumentOutOfRangeException(nameof(mappedEvent), mappedEvent, null),
    };
}
