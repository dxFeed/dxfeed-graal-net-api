// <copyright file="NuamOrderMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Native.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Custom;

internal sealed class NuamOrderMapper : OrderBaseMapper<NuamOrder, NuamOrderNative>
{
    private static readonly OrderMapper OrderMapper = new();

    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((NuamOrderNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((NuamOrder)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((NuamOrderNative*)nativeEventType, (NuamOrder)eventType);

    public override unsafe void Release(EventTypeNative* eventType)
    {
        if (eventType == (EventTypeNative*)0)
        {
            return;
        }

        var nuamOrderNative = (NuamOrderNative*)eventType;
        nuamOrderNative->ClientOrderId.Release();
        nuamOrderNative->CustomerAccount.Release();
        nuamOrderNative->CustomerInfo.Release();
        nuamOrderNative->ExchangeInfo.Release();
        OrderMapper.Release(eventType);
    }

    protected override unsafe NuamOrder Convert(NuamOrderNative* eventType)
    {
        var order = new NuamOrder();
        Fill(eventType, order);
        return order;
    }

    protected override unsafe NuamOrderNative* Convert(NuamOrder eventType)
    {
        var ptr = AllocEventType();
        *ptr = new NuamOrderNative
        {
            Order = new() { OrderBase = CreateOrderBase(eventType), MarketMaker = eventType.MarketMaker, },
            ActorId = eventType.ActorId,
            ParticipantId = eventType.ParticipantId,
            SubmitterId = eventType.SubmitterId,
            OnBehalfOfSubmitterId = eventType.OnBehalfOfSubmitterId,
            ClientOrderId = eventType.ClientOrderId,
            CustomerAccount = eventType.CustomerAccount,
            CustomerInfo = eventType.CustomerInfo,
            ExchangeInfo = eventType.ExchangeInfo,
            TimeInForceData = eventType.TimeInForceData,
            TriggerOrderBookId = eventType.TriggerOrderBookId,
            TriggerPrice = eventType.TriggerPrice,
            TriggerSessionType = eventType.TriggerSessionType,
            OrderQuantity = eventType.OrderQuantity,
            DisplayQuantity = eventType.DisplayQuantity,
            RefreshQuantity = eventType.RefreshQuantity,
            LeavesQuantity = eventType.LeavesQuantity,
            MatchedQuantity = eventType.MatchedQuantity,
            NuamFlags = eventType.NuamFlags,
        };
        return ptr;
    }

    private static unsafe NuamOrder Fill(NuamOrderNative* eventType, NuamOrder order)
    {
        AssignOrderBase((OrderBaseNative*)eventType, order);
        order.MarketMaker = eventType->Order.MarketMaker;
        order.ActorId = eventType->ActorId;
        order.ParticipantId = eventType->ParticipantId;
        order.SubmitterId = eventType->SubmitterId;
        order.OnBehalfOfSubmitterId = eventType->OnBehalfOfSubmitterId;
        order.ClientOrderId = eventType->ClientOrderId;
        order.CustomerAccount = eventType->CustomerAccount;
        order.CustomerInfo = eventType->CustomerInfo;
        order.ExchangeInfo = eventType->ExchangeInfo;
        order.TimeInForceData = eventType->TimeInForceData;
        order.TriggerOrderBookId = eventType->TriggerOrderBookId;
        order.TriggerPrice = eventType->TriggerPrice;
        order.TriggerSessionType = eventType->TriggerSessionType;
        order.OrderQuantity = eventType->OrderQuantity;
        order.DisplayQuantity = eventType->DisplayQuantity;
        order.RefreshQuantity = eventType->RefreshQuantity;
        order.LeavesQuantity = eventType->LeavesQuantity;
        order.MatchedQuantity = eventType->MatchedQuantity;
        order.NuamFlags = eventType->NuamFlags;
        return order;
    }
}
