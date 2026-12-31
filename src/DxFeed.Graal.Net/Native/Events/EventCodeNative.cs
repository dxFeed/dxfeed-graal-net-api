// <copyright file="EventCodeNative.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Native.Events;

/// <summary>
/// A list of all events, that can be passed to/from native code, represented as a numeric code.
/// In a particular case, these are implementations <see cref="IEventType"/>.
/// </summary>
internal enum EventCodeNative
{
    /// <summary>
    /// <see cref="Quote"/>.
    /// </summary>
    Quote,

    /// <summary>
    /// <see cref="Profile"/>.
    /// </summary>
    Profile,

    /// <summary>
    /// <see cref="Summary"/>.
    /// </summary>
    Summary,

    /// <summary>
    /// <see cref="Greeks"/>.
    /// </summary>
    Greeks,

    /// <summary>
    /// <see cref="Candle"/>.
    /// </summary>
    Candle,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Candles.DailyCandle"/>.
    /// </summary>
    DailyCandle,

    /// <summary>
    /// <see cref="Underlying"/>.
    /// </summary>
    Underlying,

    /// <summary>
    /// <see cref="TheoPrice"/>.
    /// </summary>
    TheoPrice,

    /// <summary>
    /// <see cref="Trade"/>.
    /// </summary>
    Trade,

    /// <summary>
    /// <see cref="TradeETH"/>.
    /// </summary>
    TradeETH,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Misc.Configuration"/>.
    /// </summary>
    Configuration,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Misc.Message"/>.
    /// </summary>
    Message,

    /// <summary>
    /// <see cref="TimeAndSale"/>.
    /// </summary>
    TimeAndSale,

    /// <summary>
    /// <see cref="OrderBase"/>.
    /// <b>Doesn't need to be implemented. Abstract class.</b>
    /// </summary>
    OrderBase,

    /// <summary>
    /// <see cref="Order"/>.
    /// </summary>
    Order,

    /// <summary>
    /// <see cref="AnalyticOrder"/>.
    /// </summary>
    AnalyticOrder,

    /// <summary>
    /// <see cref="OtcMarketsOrder"/>.
    /// </summary>
    OtcMarketsOrder,

    /// <summary>
    /// <see cref="SpreadOrder"/>.
    /// </summary>
    SpreadOrder,

    /// <summary>
    /// <see cref="Series"/>.
    /// </summary>
    Series,

    /// <summary>
    /// <see cref="OptionSale"/>.
    /// </summary>
    OptionSale,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Misc.TextMessage"/>.
    /// </summary>
    TextMessage,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Market.MarketMaker"/>.
    /// </summary>
    MarketMaker,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Misc.TextConfiguration"/>.
    /// </summary>
    TextConfiguration,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Custom.NuamOrder"/>.
    /// </summary>
    NuamOrder,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Custom.NuamTimeAndSale"/>.
    /// </summary>
    NuamTimeAndSale,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Custom.NuamTrade"/>.
    /// </summary>
    NuamTrade,

    /// <summary>
    /// <see cref="DxFeed.Graal.Net.Events.Market.OrderImbalance"/>.
    /// </summary>
    OrderImbalance,
}
