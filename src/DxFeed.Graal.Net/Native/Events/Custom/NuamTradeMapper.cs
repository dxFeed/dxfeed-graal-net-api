// <copyright file="NuamTradeMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Native.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Custom;

internal sealed class NuamTradeMapper : TradeBaseMapper<NuamTrade, NuamTradeNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((NuamTradeNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((NuamTrade)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((NuamTradeNative*)nativeEventType, (NuamTrade)eventType);

    public override unsafe void Release(EventTypeNative* eventType) =>
        ReleaseTradeBase(eventType);

    protected override unsafe NuamTrade Convert(NuamTradeNative* eventType)
    {
        var trade = new NuamTrade();
        Fill(eventType, trade);
        return trade;
    }

    protected override unsafe NuamTradeNative* Convert(NuamTrade eventType)
    {
        var ptr = AllocEventType();
        *ptr = new NuamTradeNative
        {
            Trade = new() { TradeBase = CreateTradeBase(eventType) },
            TradeStatTime = eventType.TradeStatTime,
            LastSignificantPrice = eventType.LastSignificantPrice,
            LastPriceForAll = eventType.LastPriceForAll,
            NumberOfTrades = eventType.NumberOfTrades,
            Vwap = eventType.VWAP,
        };
        return ptr;
    }

    private static unsafe NuamTrade Fill(NuamTradeNative* eventType, NuamTrade trade)
    {
        AssignTradeBase((TradeBaseNative*)eventType, trade);
        trade.TradeStatTime = eventType->TradeStatTime;
        trade.LastSignificantPrice = eventType->LastSignificantPrice;
        trade.LastPriceForAll = eventType->LastPriceForAll;
        trade.NumberOfTrades = eventType->NumberOfTrades;
        trade.VWAP = eventType->Vwap;
        return trade;
    }
}
