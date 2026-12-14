// <copyright file="EventMapperRoundTripTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Events.Options;
using DxFeed.Graal.Net.Native.Events;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Round trip of every event through its native mapper: managed event, <c>ToNative</c>, <c>FromNative</c> and
/// <c>FillFromNative</c>, every property compared. The events of <see cref="NewEvents"/> have every property set to
/// a value that differs from the default and from the other properties of the same type, and a marker in every
/// part of a packed field, so that a field that a mapper drops, swaps with another or packs wrong is seen.
/// </summary>
[TestFixture]
public class EventMapperRoundTripTest
{
    /// <summary>
    /// The events whose mappers have a test class of their own, by event code. <see cref="OrderBase"/> is abstract
    /// and has no mapper, hence no test class.
    /// </summary>
    private static readonly Dictionary<EventCodeNative, Type?> TestedElsewhere = new()
    {
        [EventCodeNative.Quote] = typeof(QuoteMapperTest),
        [EventCodeNative.MarketMaker] = typeof(MarketMakerMapperTest),
        [EventCodeNative.OrderImbalance] = typeof(OrderImbalanceMapperTest),
        [EventCodeNative.Configuration] = typeof(ConfigurationMapperTest),
        [EventCodeNative.Message] = typeof(MessageMapperTest),
        [EventCodeNative.TextConfiguration] = typeof(TextConfigurationMapperTest),
        [EventCodeNative.TextMessage] = typeof(TextMessageMapperTest),
        [EventCodeNative.NuamOrder] = typeof(NuamMapperTest),
        [EventCodeNative.NuamTimeAndSale] = typeof(NuamMapperTest),
        [EventCodeNative.NuamTrade] = typeof(NuamMapperTest),
        [EventCodeNative.OrderBase] = null,
    };

    /// <summary>
    /// The properties that the native event does not have, so that no mapper can keep them.
    /// <c>Underlying.Expiration</c> is not in <c>dxfg_underlying_t</c> nor in the <c>Underlying</c> of the Java API;
    /// it is obsolete, and its entry goes away with the property in the next major version.
    /// </summary>
    private static readonly (Type Type, string Property)[] NotInTheNativeEvent =
    {
#pragma warning disable CS0618 // Obsolete: the reason why it is listed here.
        (typeof(Underlying), nameof(Underlying.Expiration)),
#pragma warning restore CS0618
    };

    /// <summary>The texts of the string properties: plain, empty, absent and with a non-BMP character.</summary>
    private static readonly string?[] Texts = { "text", string.Empty, null, "Saé😀" };

    /// <summary>
    /// The events of this test by event code. Each takes the text of its string properties; an event without
    /// string properties of its own takes it as its symbol.
    /// </summary>
    private static readonly Dictionary<EventCodeNative, Func<string?, IEventType>> NewEvents = new()
    {
        [EventCodeNative.Candle] = _ => NewCandle<Candle>(),
#pragma warning disable CS0618 // DailyCandle is obsolete, as in Java, but still delivered.
        [EventCodeNative.DailyCandle] = _ => NewCandle<DailyCandle>(),
#pragma warning restore CS0618
        [EventCodeNative.Greeks] = NewGreeks,
        [EventCodeNative.Series] = NewSeries,
        [EventCodeNative.TheoPrice] = NewTheoPrice,
        [EventCodeNative.Underlying] = NewUnderlying,
        [EventCodeNative.Profile] = NewProfile,
        [EventCodeNative.Summary] = NewSummary,
        [EventCodeNative.Trade] = text => FillTradeBase(new Trade(), text),
        [EventCodeNative.TradeETH] = text => FillTradeBase(new TradeETH(), text),
        [EventCodeNative.TimeAndSale] = NewTimeAndSale,
        [EventCodeNative.Order] = text => FillOrder(new Order(), text),
        [EventCodeNative.AnalyticOrder] = NewAnalyticOrder,
        [EventCodeNative.SpreadOrder] = NewSpreadOrder,
        [EventCodeNative.OtcMarketsOrder] = NewOtcMarketsOrder,
        [EventCodeNative.OptionSale] = NewOptionSale,
    };

    private static IEnumerable<EventCodeNative> Codes => NewEvents.Keys;

    private static IEnumerable<TestCaseData> CodesAndTexts =>
        NewEvents.Keys.SelectMany(code => Texts.Select(text => new TestCaseData(code, text)));

    [Test]
    public void EveryEventCodeWithAMapperIsTested()
    {
        var untested = AllEventCodes().Except(NewEvents.Keys).Except(TestedElsewhere.Keys);

        Assert.That(untested, Is.Empty, "Event codes that this test and no test of their own cover");
    }

    [TestCaseSource(nameof(Codes))]
    public void TheEventSetsEveryProperty(EventCodeNative code)
    {
        var eventType = NewEvents[code]("text");
        var defaults = (IEventType)Activator.CreateInstance(eventType.GetType())!;

        // A read-only property (an event source, a sum of two volumes) follows from the others.
        var unset = Properties(eventType.GetType())
            .Where(property => property.CanWrite)
            .Where(property => Same(property.GetValue(eventType), property.GetValue(defaults)))
            .Select(property => property.Name);

        Assert.That(unset, Is.Empty, $"Properties of {eventType.GetType().Name} the test leaves at the default");
    }

    [TestCaseSource(nameof(CodesAndTexts))]
    public void TheMapperKeepsEveryProperty(EventCodeNative code, string? text) =>
        AssertRoundTrip(code, NewEvents[code](text));

    /// <summary>
    /// The default event has the sentinels of the Java API: <see cref="double.NaN"/> prices and sizes, zero times.
    /// </summary>
    [TestCaseSource(nameof(Codes))]
    public void TheMapperKeepsTheDefaultEvent(EventCodeNative code)
    {
        var eventType = (IEventType)Activator.CreateInstance(NewEvents[code](null).GetType())!;
        eventType.EventSymbol = code is EventCodeNative.Candle or EventCodeNative.DailyCandle ? "IBM{=d}" : "IBM";

        AssertRoundTrip(code, eventType);
    }

    /// <summary>
    /// What the obsolete <c>Underlying.Expiration</c> documents: the event does not carry it, so a new event has 0
    /// and a filled one keeps its own value (as <c>DXFeed.GetLastEvent</c> fills the event it is given).
    /// </summary>
    [Test]
    public unsafe void UnderlyingExpirationIsNotCarried()
    {
        var mapper = EventMapper.GetEventMapperByEventCode(EventCodeNative.Underlying);
#pragma warning disable CS0618 // The obsolete property is what the test is about.
        var native = mapper.ToNative(new Underlying("IBM") { Expiration = 14261 });
        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(((Underlying)mapper.FromNative(native)).Expiration, Is.Zero);
                var given = new Underlying { Expiration = 14262 };
                Assert.That(((Underlying)mapper.FillFromNative(native, given)).Expiration, Is.EqualTo(14262));
            });
        }
#pragma warning restore CS0618
        finally
        {
            mapper.Release(native);
        }
    }

    [TestCaseSource(nameof(Codes))]
    public unsafe void ReleasingANullPointerDoesNothing(EventCodeNative code) =>
        Assert.DoesNotThrow(() => EventMapper.GetEventMapperByEventCode(code).Release((EventTypeNative*)0));

    private static unsafe void AssertRoundTrip(EventCodeNative code, IEventType eventType)
    {
        var mapper = EventMapper.GetEventMapperByEventCode(code);
        var native = mapper.ToNative(eventType);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(code));
            var converted = mapper.FromNative(native);
            var filled = mapper.FillFromNative(native, (IEventType)Activator.CreateInstance(eventType.GetType())!);
            Assert.Multiple(() =>
            {
                foreach (var result in new[] { converted, filled })
                {
                    Assert.That(result.GetType(), Is.EqualTo(eventType.GetType()));
                    foreach (var property in Properties(eventType.GetType()))
                    {
                        var expected = property.GetValue(eventType);
                        var actual = property.GetValue(result);
                        Assert.That(
                            Same(actual, expected),
                            Is.True,
                            $"{eventType.GetType().Name}.{property.Name}: {Format(actual)} instead of {Format(expected)}");
                    }
                }
            });
        }
        finally
        {
            mapper.Release(native);
        }
    }

    /// <summary>
    /// Gets the instance properties of an event, public and internal (the packed <c>Flags</c> are internal), but
    /// those of <see cref="NotInTheNativeEvent"/>.
    /// </summary>
    private static IEnumerable<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .Where(property => !NotInTheNativeEvent.Contains((type, property.Name)))
            .OrderBy(property => property.Name, StringComparer.Ordinal);

    /// <summary>
    /// Compares two property values: <see cref="double.NaN"/> is the same as itself, and an object other than a
    /// string or a value (a <see cref="CandleSymbol"/>, an event source) by its text.
    /// </summary>
    private static bool Same(object? a, object? b) =>
        a switch
        {
            null => b == null,
            double x => b is double y && x.Equals(y),
            string or ValueType => a.Equals(b),
            _ => b != null && a.GetType() == b.GetType() && a.ToString() == b.ToString(),
        };

    private static string Format(object? value) =>
        value switch
        {
            null => "null",
            string text => $"\"{text}\"",
            _ => value.ToString() ?? string.Empty,
        };

    private static EventCodeNative[] AllEventCodes() =>
#if NET5_0_OR_GREATER
        Enum.GetValues<EventCodeNative>();
#else
        (EventCodeNative[])Enum.GetValues(typeof(EventCodeNative));
#endif

    private static T NewCandle<T>()
        where T : Candle, new() =>
        new()
        {
            EventSymbol = "IBM{=5m,price=mark}",
            EventTime = 1796040000001L,
            EventFlags = EventFlags.SnapshotBegin | EventFlags.SnapShotMode,
            Time = 1796040000123L,
            Sequence = 4567,
            Count = long.MaxValue,
            Open = 1.25,
            High = 2.5,
            Low = 0.75,
            Close = 1.5,
            Volume = 1000.5,
            VWAP = 1.375,
            BidVolume = 400.25,
            AskVolume = 600.125,
            ImpVolatility = 0.3,
            OpenInterest = 12345.5,
        };

    private static Greeks NewGreeks(string? text) =>
        new()
        {
            EventSymbol = text,
            EventTime = 1796040000001L,
            EventFlags = EventFlags.TxPending | EventFlags.SnapshotEnd,
            Index = long.MaxValue,
            Price = 10.25,
            Volatility = 0.35,
            Delta = 0.5,
            Gamma = 0.05,
            Theta = -0.01,
            Rho = 0.02,
            Vega = 0.15,
        };

    private static Series NewSeries(string? text) =>
        new()
        {
            EventSymbol = text,
            EventTime = 1796040000001L,
            EventFlags = EventFlags.SnapshotSnip,
            Index = 0x0123456789ABCDEFL,
            Time = 1796040000123L,
            Sequence = 4567,
            Expiration = 20800,
            Volatility = 0.25,
            CallVolume = 100.5,
            PutVolume = 200.25,
            PutCallRatio = 1.99,
            ForwardPrice = 101.5,
            Dividend = 0.75,
            Interest = 0.04,
        };

    private static TheoPrice NewTheoPrice(string? text) =>
        new()
        {
            EventSymbol = text,
            EventTime = 1796040000001L,
            EventFlags = EventFlags.RemoveEvent,
            Time = 1796040000123L,
            Sequence = 4567,
            Price = 12.5,
            UnderlyingPrice = 101.25,
            Delta = 0.45,
            Gamma = 0.03,
            Dividend = 0.5,
            Interest = 0.035,
        };

    private static Underlying NewUnderlying(string? text) =>
        new()
        {
            EventSymbol = text,
            EventTime = 1796040000001L,
            EventFlags = EventFlags.SnapshotBegin,
            Time = 1796040000123L,
            Sequence = 4567,
            Volatility = 0.2,
            FrontVolatility = 0.25,
            BackVolatility = 0.3,
            CallVolume = 1000.5,
            PutVolume = 800.25,
            PutCallRatio = 0.8,
        };

    private static Profile NewProfile(string? text) =>
        new()
        {
            EventSymbol = "IBM",
            EventTime = 1796040000001L,
            Description = text,
            ShortSaleRestriction = ShortSaleRestriction.Inactive,
            TradingStatus = TradingStatus.Active,
            StatusReason = text + " reason",
            HaltStartTime = long.MinValue,
            HaltEndTime = long.MaxValue,
            HighLimitPrice = 110.5,
            LowLimitPrice = 90.25,
            High52WeekPrice = 150.75,
            Low52WeekPrice = 60.125,
            Beta = 1.1,
            EarningsPerShare = 5.5,
            DividendFrequency = 4,
            ExDividendAmount = 0.65,
            ExDividendDayId = 20500,
            Shares = 1e9,
            FreeFloat = 9e8,
        };

    private static Summary NewSummary(string? text) =>
        new()
        {
            EventSymbol = text,
            EventTime = 1796040000001L,
            DayId = 20800,
            DayOpenPrice = 100.5,
            DayHighPrice = 105.25,
            DayLowPrice = 99.75,
            DayClosePrice = 104.125,
            DayClosePriceType = PriceType.Final,
            PrevDayId = 20799,
            PrevDayClosePrice = 100.0625,
            PrevDayClosePriceType = PriceType.Preliminary,
            PrevDayVolume = 123456.5,
            OpenInterest = long.MaxValue,
        };

    private static T FillTradeBase<T>(T trade, string? text)
        where T : TradeBase
    {
        trade.EventSymbol = text;
        trade.EventTime = 1796040000001L;
        trade.Time = 1796040000123L;
        trade.Sequence = 4567;
        trade.TimeNanoPart = 789;
        trade.ExchangeCode = 'Q';
        trade.Price = 100.5;
        trade.Change = -0.25;
        trade.Size = 300.75;
        trade.DayId = 20800;
        trade.DayVolume = 1e6;
        trade.DayTurnover = 1.5e8;
        trade.TickDirection = Direction.ZeroUp;
        trade.IsExtendedTradingHours = true;
        trade.TradeId = long.MaxValue;
        return trade;
    }

    private static TimeAndSale NewTimeAndSale(string? text) =>
        new()
        {
            EventSymbol = "IBM",
            EventTime = 1796040000001L,
            EventFlags = EventFlags.SnapshotEnd,
            Index = 0x0123456789ABCDEFL,
            TimeNanoPart = 789,
            ExchangeCode = 'Q',
            Price = 100.5,
            Size = 300.75,
            BidPrice = 100.25,
            AskPrice = 100.75,
            ExchangeSaleConditions = text,
            TradeThroughExempt = 'X',
            AggressorSide = Side.Sell,
            IsSpreadLeg = true,
            IsExtendedTradingHours = true,
            IsValidTick = true,
            Type = TimeAndSaleType.Cancel,
            Buyer = text + " buyer",
            Seller = text + " seller",
            TradeId = long.MinValue,
        };

    private static T FillOrderBase<T>(T order, string? text)
        where T : OrderBase
    {
        order.EventSymbol = text;
        order.EventTime = 1796040000001L;
        order.EventFlags = EventFlags.TxPending | EventFlags.SnapshotBegin;
        order.Index = ((long)OrderSource.NTV.Id << 32) | 0x12345678L;
        order.TimeSequence = (1796040000L << 32) | (123L << 22) | 4567L;
        order.TimeNanoPart = 789;
        order.Action = OrderAction.Partial;
        order.ActionTime = 1796040000456L;
        order.OrderId = 0x1122334455667788L;
        order.AuxOrderId = long.MaxValue;
        order.Price = 100.5;
        order.Size = 300.75;
        order.ExecutedSize = 100.25;
        order.Count = 7;
        order.TradeId = 0x0102030405060708L;
        order.TradePrice = 100.125;
        order.TradeSize = 50.5;
        order.ExchangeCode = 'Q';
        order.OrderSide = Side.Sell;
        order.Scope = Scope.Order;
        return order;
    }

    private static T FillOrder<T>(T order, string? text)
        where T : Order
    {
        FillOrderBase(order, "IBM");
        order.MarketMaker = text;
        return order;
    }

    private static AnalyticOrder NewAnalyticOrder(string? text)
    {
        var order = FillOrder(new AnalyticOrder(), text);
        order.IcebergPeakSize = 10.5;
        order.IcebergHiddenSize = 20.25;
        order.IcebergExecutedSize = 5.125;
        order.IcebergType = IcebergType.Synthetic;
        return order;
    }

    private static SpreadOrder NewSpreadOrder(string? text)
    {
        var order = FillOrderBase(new SpreadOrder(), "IBM");
        order.SpreadSymbol = text;
        return order;
    }

    private static OtcMarketsOrder NewOtcMarketsOrder(string? text)
    {
        var order = FillOrder(new OtcMarketsOrder(), text);
        order.QuoteAccessPayment = -30;
        order.IsOpen = true;
        order.IsUnsolicited = true;
        order.OtcMarketsPriceType = OtcMarketsPriceType.Wanted;
        order.IsSaturated = true;
        order.IsAutoExecution = true;
        order.IsNmsConditional = true;
        return order;
    }

    private static OptionSale NewOptionSale(string? text) =>
        new()
        {
            EventSymbol = "IBM",
            EventTime = 1796040000001L,
            EventFlags = EventFlags.RemoveEvent | EventFlags.SnapshotSnip,
            Index = 0x0123456789ABCDEFL,
            TimeSequence = (1796040000L << 32) | (123L << 22) | 4567L,
            TimeNanoPart = 789,
            ExchangeCode = 'Q',
            Price = 2.5,
            Size = 30.75,
            BidPrice = 2.25,
            AskPrice = 2.75,
            ExchangeSaleConditions = text,
            TradeThroughExempt = 'X',
            AggressorSide = Side.Buy,
            IsSpreadLeg = true,
            IsExtendedTradingHours = true,
            IsValidTick = true,
            Type = TimeAndSaleType.Correction,
            UnderlyingPrice = 101.5,
            Volatility = 0.3,
            Delta = 0.55,
            OptionSymbol = text + " option",
        };
}
