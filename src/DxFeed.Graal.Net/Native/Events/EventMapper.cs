// <copyright file="EventMapper.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Native.Events.Candles;
using DxFeed.Graal.Net.Native.Events.Custom;
using DxFeed.Graal.Net.Native.Events.Market;
using DxFeed.Graal.Net.Native.Events.Misc;
using DxFeed.Graal.Net.Native.Events.Options;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Events;

/// <summary>
/// A collection of static methods for mapping unmanaged native events (<see cref="EventTypeNative"/>)
/// to an <see cref="IEventType"/>.
/// </summary>
internal static class EventMapper
{
    private static readonly QuoteMapper QuoteMapper = new();
    private static readonly ProfileMapper ProfileMapper = new();
    private static readonly SummaryMapper SummaryMapper = new();
    private static readonly GreeksMapper GreeksMapper = new();
    private static readonly CandleMapper<Candle> CandleMapper = new();
#pragma warning disable CS0618 // DailyCandle is obsolete, as in Java, but still delivered.
    private static readonly CandleMapper<DailyCandle> DailyCandleMapper = new();
#pragma warning restore CS0618
    private static readonly UnderlyingMapper UnderlyingMapper = new();
    private static readonly TheoPriceMapper TheoPriceMapper = new();
    private static readonly TradeMapper TradeMapper = new();
    private static readonly TradeETHMapper TradeETHMapper = new();
    private static readonly ConfigurationMapper ConfigurationMapper = new();
    private static readonly TimeAndSaleMapper TimeAndSaleMapper = new();
    private static readonly OrderMapper OrderMapper = new();
    private static readonly AnalyticOrderMapper AnalyticOrderMapper = new();
    private static readonly SpreadOrderMapper SpreadOrderMapper = new();
    private static readonly OtcMarketsOrderMapper OtcMarketsOrderMapper = new();
    private static readonly SeriesMapper SeriesMapper = new();
    private static readonly OptionSaleMapper OptionSaleMapper = new();
    private static readonly TextMessageMapper TextMessageMapper = new();
    private static readonly MessageMapper MessageMapper = new();
    private static readonly TextConfigurationMapper TextConfigurationMapper = new();
    private static readonly MarketMakerMapper MarketMakerMapper = new();
    private static readonly OrderImbalanceMapper OrderImbalanceMapper = new();
    private static readonly NuamOrderMapper NuamOrderMapper = new();
    private static readonly NuamTimeAndSaleMapper NuamTimeAndSaleMapper = new();
    private static readonly NuamTradeMapper NuamTradeMapper = new();

    /// <summary>
    /// Creates a specific collection of <see cref="IEventType"/> from a <see cref="ListNative{T}"/> unsafe pointer.
    /// </summary>
    /// <param name="list">The unsafe pointer to <see cref="ListNative{T}"/>.</param>
    /// <returns>The collection of <see cref="IEventType"/>.</returns>
    /// <exception cref="NotImplementedException">
    /// If specific <see cref="EventTypeNative.EventCode"/> inside <see cref="ListNative{T}"/> not implement.
    /// </exception>
    public static unsafe ICollection<IEventType> FromNative(ListNative<EventTypeNative>* list) =>
        FromNative(list->Elements, list->Size);

    /// <summary>
    /// Creates a specific collection of <see cref="IEventType"/> from a <see cref="EventTypeNative"/> unsafe pointers.
    /// </summary>
    /// <param name="eventTypeNative">The unsafe pointer-to-pointer to <see cref="EventTypeNative"/>.</param>
    /// <param name="size">The count of event.</param>
    /// <returns>The collection of <see cref="IEventType"/>.</returns>
    /// <exception cref="NotImplementedException">
    /// If specific <see cref="EventTypeNative.EventCode"/> inside <see cref="EventTypeNative"/> not implement.
    /// </exception>
    public static unsafe ICollection<IEventType> FromNative(EventTypeNative** eventTypeNative, int size)
    {
        var eventList = new List<IEventType>(size);
        for (var i = 0; i < size; ++i)
        {
            eventList.Add(FromNative(eventTypeNative[i]));
        }

        return eventList;
    }

    /// <summary>
    /// Creates a list of <see cref="IEventType"/> from a <see cref="ListNative{T}"/> unsafe pointer, one event at a
    /// time: an event that cannot be mapped (an event code without a mapper or a mapper that fails) is skipped and
    /// passed to <paramref name="skipped"/>, and the other events are mapped.
    /// </summary>
    /// <param name="list">The unsafe pointer to <see cref="ListNative{T}"/>.</param>
    /// <param name="skipped">
    /// Called for each skipped event with its event code and the exception of the mapping; it must not throw.
    /// </param>
    /// <returns>The mapped events, in the order of the native list.</returns>
    public static unsafe List<IEventType> FromNativeSkippingUnmapped(
        ListNative<EventTypeNative>* list,
        Action<EventCodeNative, Exception> skipped)
    {
        var size = list->Size;
        var eventList = new List<IEventType>(size);
        for (var i = 0; i < size; ++i)
        {
            var eventTypeNative = list->Elements[i];
            try
            {
                eventList.Add(FromNative(eventTypeNative));
            }
            catch (Exception e)
            {
                skipped(eventTypeNative->EventCode, e);
            }
        }

        return eventList;
    }

    /// <summary>
    /// Creates a specific <see cref="IEventType"/> from a <see cref="EventTypeNative"/> unsafe pointer.
    /// The specific type of <see cref="IEventType"/> define by <see cref="EventTypeNative.EventCode"/>.
    /// </summary>
    /// <param name="eventTypeNative">The unsafe pointer to <see cref="EventTypeNative"/>.</param>
    /// <returns>The created <see cref="IEventType"/>.</returns>
    /// <exception cref="NotImplementedException">
    /// If specific <see cref="EventTypeNative.EventCode"/> not implement.
    /// </exception>
    public static unsafe IEventType FromNative(EventTypeNative* eventTypeNative) =>
        GetEventMapperByEventCode(eventTypeNative->EventCode).FromNative(eventTypeNative);

    /// <summary>
    /// Creates a managed event from a native event that the SDK returned, then releases the native event
    /// (also when the conversion fails).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="eventTypeNative">The native event; must not be <c>null</c>.</param>
    /// <typeparam name="T">The type of the event.</typeparam>
    /// <returns>The created event.</returns>
    /// <exception cref="InvalidCastException">If the event is not a <typeparamref name="T"/>.</exception>
    public static unsafe T TakeEvent<T>(nint thread, EventTypeNative* eventTypeNative)
        where T : IEventType
    {
        try
        {
            return (T)FromNative(eventTypeNative);
        }
        finally
        {
            EventTypeNative.Release(thread, eventTypeNative);
        }
    }

    /// <summary>
    /// Creates a list of managed events from a native list of events that the SDK returned, then releases the native
    /// list with its events (also when the conversion fails).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="list">The native list; <c>null</c> gives an empty list.</param>
    /// <typeparam name="T">The type of the events.</typeparam>
    /// <returns>The new list of the events, in the order of the native list.</returns>
    /// <exception cref="InvalidCastException">If an event is not a <typeparamref name="T"/>.</exception>
    public static unsafe List<T> TakeList<T>(nint thread, ListNative<EventTypeNative>* list)
        where T : IEventType
    {
        if (list == null)
        {
            return new List<T>();
        }

        try
        {
            var result = new List<T>(list->Size);
            for (var i = 0; i < list->Size; ++i)
            {
                result.Add((T)FromNative(list->Elements[i]));
            }

            return result;
        }
        finally
        {
            EventTypeNative.ReleaseList(thread, list);
        }
    }

    public static unsafe IEventType FillFromNative(EventTypeNative* eventTypeNative, IEventType eventType) =>
        GetEventMapperByEventCode(eventTypeNative->EventCode).FillFromNative(eventTypeNative, eventType);

    public static unsafe EventTypeNative* ToNative(IEventType eventType) =>
        GetEventMapperByEventCode(eventType).ToNative(eventType);

    public static unsafe ListNative<EventTypeNative>* ToNative(IEnumerable<IEventType> eventType) =>
        ListNative<EventTypeNative>.Create(eventType, e => (nint)ToNative(e));

    public static unsafe void Release(EventTypeNative* eventType) =>
        GetEventMapperByEventCode(eventType->EventCode).Release(eventType);

    public static unsafe void Release(ListNative<EventTypeNative>* eventType) =>
        ListNative<EventTypeNative>.Release(eventType, e => Release((EventTypeNative*)e));

    public static IEventMapper GetEventMapperByEventCode(IEventType eventType) =>
        GetEventMapperByEventCode(EventCodeAttribute.GetEventCode(eventType.GetType()));

    public static IEventMapper GetEventMapperByEventCode(EventCodeNative eventCode) =>
        eventCode switch
        {
            EventCodeNative.Quote => QuoteMapper,
            EventCodeNative.Profile => ProfileMapper,
            EventCodeNative.Summary => SummaryMapper,
            EventCodeNative.Greeks => GreeksMapper,
            EventCodeNative.Candle => CandleMapper,
            EventCodeNative.Underlying => UnderlyingMapper,
            EventCodeNative.TheoPrice => TheoPriceMapper,
            EventCodeNative.Trade => TradeMapper,
            EventCodeNative.TradeETH => TradeETHMapper,
            EventCodeNative.TimeAndSale => TimeAndSaleMapper,
            EventCodeNative.Order => OrderMapper,
            EventCodeNative.AnalyticOrder => AnalyticOrderMapper,
            EventCodeNative.SpreadOrder => SpreadOrderMapper,
            EventCodeNative.Series => SeriesMapper,
            EventCodeNative.OptionSale => OptionSaleMapper,
            EventCodeNative.TextMessage => TextMessageMapper,
            EventCodeNative.TextConfiguration => TextConfigurationMapper,
            EventCodeNative.MarketMaker => MarketMakerMapper,
            EventCodeNative.OrderImbalance => OrderImbalanceMapper,
            EventCodeNative.NuamOrder => NuamOrderMapper,
            EventCodeNative.NuamTimeAndSale => NuamTimeAndSaleMapper,
            EventCodeNative.NuamTrade => NuamTradeMapper,
            EventCodeNative.DailyCandle => DailyCandleMapper,
            EventCodeNative.OrderBase => throw new NotImplementedException(),
            EventCodeNative.Configuration => ConfigurationMapper,
            EventCodeNative.Message => MessageMapper,
            EventCodeNative.OtcMarketsOrder => OtcMarketsOrderMapper,
            _ => throw new ArgumentException($"Unknown {nameof(EventCodeNative)}: {eventCode}"),
        };
}
