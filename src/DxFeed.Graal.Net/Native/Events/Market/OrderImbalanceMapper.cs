// <copyright file="OrderImbalanceMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Market;

internal sealed class OrderImbalanceMapper : EventTypeMapper<OrderImbalance, OrderImbalanceNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((OrderImbalanceNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((OrderImbalance)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((OrderImbalanceNative*)nativeEventType, (OrderImbalance)eventType);

    public override unsafe void Release(EventTypeNative* eventType) =>
        ReleaseEventType(eventType);

    protected override unsafe OrderImbalance Convert(OrderImbalanceNative* eventType)
    {
        var orderImbalance = new OrderImbalance();
        Fill(eventType, orderImbalance);
        return orderImbalance;
    }

    protected override unsafe OrderImbalanceNative* Convert(OrderImbalance eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            SourceId = eventType.EventSource.Id,
            TimeSequence = eventType.TimeSequence,
            RefPrice = eventType.RefPrice,
            PairedSize = eventType.PairedSize,
            ImbalanceSize = eventType.ImbalanceSize,
            NearPrice = eventType.NearPrice,
            FarPrice = eventType.FarPrice,
            Flags = eventType.Flags,
        };
        return ptr;
    }

    private static unsafe OrderImbalance Fill(OrderImbalanceNative* eventType, OrderImbalance orderImbalance)
    {
        AssignEventType((EventTypeNative*)eventType, orderImbalance);
        orderImbalance.EventSource = OrderSource.ValueOf(eventType->SourceId);
        orderImbalance.TimeSequence = eventType->TimeSequence;
        orderImbalance.RefPrice = eventType->RefPrice;
        orderImbalance.PairedSize = eventType->PairedSize;
        orderImbalance.ImbalanceSize = eventType->ImbalanceSize;
        orderImbalance.NearPrice = eventType->NearPrice;
        orderImbalance.FarPrice = eventType->FarPrice;
        orderImbalance.Flags = eventType->Flags;
        return orderImbalance;
    }
}
