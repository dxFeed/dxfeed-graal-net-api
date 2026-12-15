// <copyright file="CandleMapperTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Threading.Tasks;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Candles;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The candle symbol of a received candle comes from <see cref="CandleSymbolCache"/>, which parses each symbol once:
/// it is the same as <see cref="CandleSymbol.ValueOf(string)"/> of the symbol the native event carries.
/// </summary>
[TestFixture]
[NonParallelizable] // Empties the cache that every candle mapper shares.
public class CandleMapperTest
{
    // As the native event carries them, not normalized: a prefix of the next symbol and the other way round,
    // attributes in another order and with default values, non-ASCII, and symbols seen before.
    private static readonly string[] Symbols =
    {
        "AAPL", "AAPL{=5m}", "AAPL", "AAPL{=5m}x", "AAPL{=5m}", "AAPL{price=bid,=5m}", "AAPL{=5m,price=bid}",
        "IBM{=d,tho=true,a=s}", "IBM{=d,price=last}", "\u00c9\u20ac{=1h}", "\u00c9\u20ac", "/ESZ26{=5m}", "AAPL",
    };

    [SetUp]
    public void EmptyCache() => CandleSymbolCache.Clear();

    [Test]
    public unsafe void ReceivedCandleHasTheSymbolParsed()
    {
        foreach (var symbol in Symbols)
        {
            var candle = Receive(symbol, 1234);
            var expected = CandleSymbol.ValueOf(symbol);
            Assert.Multiple(() =>
            {
                Assert.That(candle.CandleSymbol, Is.EqualTo(expected), symbol);
                Assert.That(candle.EventSymbol, Is.EqualTo(expected.ToString()), symbol);
                Assert.That(candle.CandleSymbol!.BaseSymbol, Is.EqualTo(expected.BaseSymbol), symbol);
                Assert.That(candle.CandleSymbol.Period, Is.EqualTo(expected.Period), symbol);
                Assert.That(candle.CandleSymbol.Price, Is.EqualTo(expected.Price), symbol);
                Assert.That(candle.EventTime, Is.EqualTo(1234), symbol);
            });
        }
    }

    [Test]
    public void CandlesOfOneSymbolShareItsCandleSymbol()
    {
        var first = Receive("AAPL{=5m}");
        var next = Receive("AAPL{=5m}");
        Receive("IBM{=5m}");
        var afterAnother = Receive("AAPL{=5m}");
        Assert.Multiple(() =>
        {
            Assert.That(next.CandleSymbol, Is.SameAs(first.CandleSymbol));
            Assert.That(afterAnother.CandleSymbol, Is.SameAs(first.CandleSymbol));
        });
    }

    [Test]
    public unsafe void FilledCandleTakesTheSymbolAndTime()
    {
        var native = Native("AAPL{=5m}", 1234);
        try
        {
            var candle = new Candle(CandleSymbol.ValueOf("IBM{=d}")) { EventTime = 1 };
            EventMapper.FillFromNative(native, candle);
            Assert.Multiple(() =>
            {
                Assert.That(candle.CandleSymbol, Is.EqualTo(CandleSymbol.ValueOf("AAPL{=5m}")));
                Assert.That(candle.EventTime, Is.EqualTo(1234));
            });
        }
        finally
        {
            EventMapper.Release(native);
        }
    }

    [Test]
    public void ReceivedCandleWithoutSymbolHasTheSymbolOfNull()
    {
        var candle = Receive(null);
        Assert.Multiple(() =>
        {
            Assert.That(candle.CandleSymbol, Is.EqualTo(CandleSymbol.ValueOf(null)));
            Assert.That(candle.EventSymbol, Is.Null);
        });
    }

    // Not the string "null", which would come back as a candle of the symbol "null".
    [Test]
    public unsafe void CandleWithoutSymbolGoesToNativeWithoutSymbol()
    {
        var native = EventMapper.ToNative(new Candle(CandleSymbol.ValueOf(null)));
        try
        {
            Assert.That(native->EventSymbol.NativeStringPtr, Is.EqualTo((nint)0));
        }
        finally
        {
            EventMapper.Release(native);
        }
    }

    [Test]
    public void FullCacheTakesNewSymbolsOnlyOnceEmptied()
    {
        for (var i = 0; i < CandleSymbolCache.Capacity; ++i)
        {
            Receive($"S{i}{{=5m}}");
        }

        Assert.Multiple(() =>
        {
            Assert.That(SharedAfterAnotherSymbol("NEW{=5m}"), Is.False, "full");
            CandleSymbolCache.MakeEmptyingDue();
            Assert.That(SharedAfterAnotherSymbol("NEWER{=5m}"), Is.True, "emptied");
            Assert.That(SharedAfterAnotherSymbol("S0{=5m}"), Is.True, "the old symbols are taken again");
        });
    }

    [Test]
    public void SymbolsBeyondTheCapacityAreStillParsed()
    {
        for (var round = 0; round < 2; ++round)
        {
            for (var i = 0; i < CandleSymbolCache.Capacity + 10; ++i)
            {
                var symbol = $"S{i}{{=5m}}";
                Assert.That(Receive(symbol).CandleSymbol, Is.EqualTo(CandleSymbol.ValueOf(symbol)), symbol);
            }
        }
    }

    [Test]
    public void ConcurrentReceiversGetTheirOwnSymbols() =>
        Parallel.For(0, 8, thread =>
        {
            for (var i = 0; i < 2000; ++i)
            {
                var symbol = Symbols[(thread + i) % Symbols.Length];
                Assert.That(Receive(symbol).CandleSymbol, Is.EqualTo(CandleSymbol.ValueOf(symbol)), symbol);
            }
        });

    // Whether two candles of the symbol with a candle of another symbol between them share one CandleSymbol, which
    // only the cache gives them.
    private static bool SharedAfterAnotherSymbol(string symbol)
    {
        var first = Receive(symbol);
        Receive("OTHER{=5m}");
        var second = Receive(symbol);
        Assert.That(second.CandleSymbol, Is.EqualTo(first.CandleSymbol), symbol);
        return ReferenceEquals(first.CandleSymbol, second.CandleSymbol);
    }

    private static unsafe Candle Receive(string? symbol, long time = 0)
    {
        var native = Native(symbol, time);
        try
        {
            return (Candle)EventMapper.FromNative(native);
        }
        finally
        {
            EventMapper.Release(native);
        }
    }

    // A native candle with the symbol as given: through Candle it would be normalized on the way.
    private static unsafe EventTypeNative* Native(string? symbol, long time)
    {
        var native = EventMapper.ToNative(new Candle { EventTime = time });
        native->EventSymbol.Release();
        native->EventSymbol = symbol;
        return native;
    }
}
