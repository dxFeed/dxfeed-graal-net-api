// <copyright file="TimeAndSaleBaseMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Market;

/// <summary>
/// The common part of the mappers of <see cref="TimeAndSale"/> and its subclasses,
/// whose native structures start with a <see cref="TimeAndSaleNative"/>.
/// </summary>
/// <typeparam name="TTimeAndSale">The time and sale event type.</typeparam>
/// <typeparam name="TTimeAndSaleNative">The native structure of the event type.</typeparam>
internal abstract class TimeAndSaleBaseMapper<TTimeAndSale, TTimeAndSaleNative>
    : EventTypeMapper<TTimeAndSale, TTimeAndSaleNative>
    where TTimeAndSale : TimeAndSale, new()
    where TTimeAndSaleNative : unmanaged
{
    protected static unsafe TTimeAndSale AssignTimeAndSale(TimeAndSaleNative* eventType, TTimeAndSale timeAndSale)
    {
        AssignEventType((EventTypeNative*)eventType, timeAndSale);
        timeAndSale.EventFlags = eventType->EventFlags;
        timeAndSale.Index = eventType->Index;
        timeAndSale.TimeNanoPart = eventType->TimeNanoPart;
        timeAndSale.ExchangeCode = eventType->ExchangeCode;
        timeAndSale.Price = eventType->Price;
        timeAndSale.Size = eventType->Size;
        timeAndSale.BidPrice = eventType->BidPrice;
        timeAndSale.AskPrice = eventType->AskPrice;
        timeAndSale.ExchangeSaleConditions = eventType->ExchangeSaleConditions;
        timeAndSale.Flags = eventType->Flags;
        timeAndSale.Buyer = eventType->Buyer;
        timeAndSale.Seller = eventType->Seller;
        timeAndSale.TradeId = eventType->TradeId;

        return timeAndSale;
    }

    protected static TimeAndSaleNative CreateTimeAndSale(TTimeAndSale eventType) =>
        new()
        {
            EventType = CreateEventType(eventType),
            EventFlags = eventType.EventFlags,
            Index = eventType.Index,
            TimeNanoPart = eventType.TimeNanoPart,
            ExchangeCode = eventType.ExchangeCode,
            Price = eventType.Price,
            Size = eventType.Size,
            BidPrice = eventType.BidPrice,
            AskPrice = eventType.AskPrice,
            ExchangeSaleConditions = eventType.ExchangeSaleConditions,
            Flags = eventType.Flags,
            Buyer = eventType.Buyer,
            Seller = eventType.Seller,
            TradeId = eventType.TradeId,
        };

    protected unsafe void ReleaseTimeAndSale(EventTypeNative* eventType)
    {
        if (eventType == (EventTypeNative*)0)
        {
            return;
        }

        var timeAndSaleNative = (TimeAndSaleNative*)eventType;
        timeAndSaleNative->Seller.Release();
        timeAndSaleNative->Buyer.Release();
        timeAndSaleNative->ExchangeSaleConditions.Release();
        ReleaseEventType(eventType);
    }
}
