// <copyright file="DailyCandleTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Candles;

namespace DxFeed.Graal.Net.Tests.Events.Candles;

#pragma warning disable CS0618 // DailyCandle is obsolete, as in Java.

[TestFixture]
public class DailyCandleTest
{
    // 2026-11-30T00:00:00Z.
    private const long Time = 1795996800000L;

    // DXFG_EVENT_DAILY_CANDLE in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.DailyCandle, Is.EqualTo(5));

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(DailyCandle)));

    [Test]
    public void ToStringNamesTheDailyCandle()
    {
        var candle = new DailyCandle(CandleSymbol.ValueOf("AAPL{=d}")) { Close = 1.5 };

        Assert.That(candle.ToString(), Does.StartWith("DailyCandle{AAPL{=d}, eventTime=").And.Contains("close=1.5"));
    }

    [Test]
    public unsafe void TheMapperKeepsEveryFieldAndTheType()
    {
        var mapper = new CandleMapper<DailyCandle>();
        var candle = Filled(new DailyCandle(CandleSymbol.ValueOf("AAPL{=d}")));

        var native = mapper.ToNative(candle);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.DailyCandle));
            AssertFields(mapper.FromNative(native), candle);
            AssertFields(mapper.FillFromNative(native, new DailyCandle()), candle);
        }
        finally
        {
            mapper.Release(native);
        }
    }

    [Test]
    public void APublishedDailyCandleIsReceivedAsADailyCandleWithAllItsFields()
    {
        const string Symbol = "AAPL{=d}";
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(DailyCandle));
        var received = new BlockingCollection<IEventType>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events)
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols(Symbol);

        var candle = Filled(new DailyCandle(CandleSymbol.ValueOf(Symbol)));
        endpoint.GetPublisher().PublishEvents(candle);

        Assert.That(received.TryTake(out var e, TimeSpan.FromSeconds(10)), Is.True, "No candle was received");
        AssertFields(e!, candle);
    }

    private static DailyCandle Filled(DailyCandle candle)
    {
        candle.EventTime = Time + 5;
        candle.Time = Time;
        candle.Sequence = 3;
        candle.Count = 42;
        candle.Open = 10.5;
        candle.High = 12.25;
        candle.Low = 9.75;
        candle.Close = 11;
        candle.Volume = 1000;
        candle.VWAP = 10.9;
        candle.BidVolume = 400;
        candle.AskVolume = 600;
        candle.ImpVolatility = 0.3;
        candle.OpenInterest = 77;
        return candle;
    }

    private static void AssertFields(IEventType e, DailyCandle expected)
    {
        Assert.That(e, Is.TypeOf<DailyCandle>());
        var actual = (DailyCandle)e;
        Assert.Multiple(() =>
        {
            Assert.That(actual.EventSymbol, Is.EqualTo(expected.EventSymbol));
            Assert.That(actual.Time, Is.EqualTo(expected.Time));
            Assert.That(actual.Sequence, Is.EqualTo(expected.Sequence));
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            Assert.That(actual.Open, Is.EqualTo(expected.Open));
            Assert.That(actual.High, Is.EqualTo(expected.High));
            Assert.That(actual.Low, Is.EqualTo(expected.Low));
            Assert.That(actual.Close, Is.EqualTo(expected.Close));
            Assert.That(actual.Volume, Is.EqualTo(expected.Volume));
            Assert.That(actual.VWAP, Is.EqualTo(expected.VWAP));
            Assert.That(actual.BidVolume, Is.EqualTo(expected.BidVolume));
            Assert.That(actual.AskVolume, Is.EqualTo(expected.AskVolume));
            Assert.That(actual.ImpVolatility, Is.EqualTo(expected.ImpVolatility));
            Assert.That(actual.OpenInterest, Is.EqualTo(expected.OpenInterest));
        });
    }
}
