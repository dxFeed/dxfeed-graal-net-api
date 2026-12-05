// <copyright file="MarketMakerMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Market;

internal sealed class MarketMakerMapper : EventTypeMapper<MarketMaker, MarketMakerNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((MarketMakerNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((MarketMaker)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((MarketMakerNative*)nativeEventType, (MarketMaker)eventType);

    public override unsafe void Release(EventTypeNative* eventType) =>
        ReleaseEventType(eventType);

    protected override unsafe MarketMaker Convert(MarketMakerNative* eventType)
    {
        var marketMaker = new MarketMaker();
        Fill(eventType, marketMaker);
        return marketMaker;
    }

    protected override unsafe MarketMakerNative* Convert(MarketMaker eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            EventFlags = eventType.EventFlags,
            Index = eventType.Index,
            BidTime = eventType.BidTime,
            BidPrice = eventType.BidPrice,
            BidSize = eventType.BidSize,
            BidCount = eventType.BidCount,
            AskTime = eventType.AskTime,
            AskPrice = eventType.AskPrice,
            AskSize = eventType.AskSize,
            AskCount = eventType.AskCount,
        };
        return ptr;
    }

    private static unsafe MarketMaker Fill(MarketMakerNative* eventType, MarketMaker marketMaker)
    {
        AssignEventType((EventTypeNative*)eventType, marketMaker);
        marketMaker.EventFlags = eventType->EventFlags;
        marketMaker.Index = eventType->Index;
        marketMaker.BidTime = eventType->BidTime;
        marketMaker.BidPrice = eventType->BidPrice;
        marketMaker.BidSize = eventType->BidSize;
        marketMaker.BidCount = eventType->BidCount;
        marketMaker.AskTime = eventType->AskTime;
        marketMaker.AskPrice = eventType->AskPrice;
        marketMaker.AskSize = eventType->AskSize;
        marketMaker.AskCount = eventType->AskCount;
        return marketMaker;
    }
}
