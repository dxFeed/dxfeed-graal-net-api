// <copyright file="NuamTimeAndSaleMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Native.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Custom;

internal sealed class NuamTimeAndSaleMapper : TimeAndSaleBaseMapper<NuamTimeAndSale, NuamTimeAndSaleNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((NuamTimeAndSaleNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((NuamTimeAndSale)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((NuamTimeAndSaleNative*)nativeEventType, (NuamTimeAndSale)eventType);

    public override unsafe void Release(EventTypeNative* eventType) =>
        ReleaseTimeAndSale(eventType);

    protected override unsafe NuamTimeAndSale Convert(NuamTimeAndSaleNative* eventType) =>
        Fill(eventType, new NuamTimeAndSale());

    protected override unsafe NuamTimeAndSaleNative* Convert(NuamTimeAndSale eventType)
    {
        var ptr = AllocEventType();
        *ptr = new NuamTimeAndSaleNative { TimeAndSale = CreateTimeAndSale(eventType), MatchId = eventType.MatchId, };
        return ptr;
    }

    private static unsafe NuamTimeAndSale Fill(NuamTimeAndSaleNative* eventType, NuamTimeAndSale timeAndSale)
    {
        AssignTimeAndSale((TimeAndSaleNative*)eventType, timeAndSale);
        timeAndSale.MatchId = eventType->MatchId;
        return timeAndSale;
    }
}
