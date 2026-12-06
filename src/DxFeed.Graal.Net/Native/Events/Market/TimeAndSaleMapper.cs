// <copyright file="TimeAndSaleMapper.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Market;

internal sealed class TimeAndSaleMapper : TimeAndSaleBaseMapper<TimeAndSale, TimeAndSaleNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((TimeAndSaleNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((TimeAndSale)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        AssignTimeAndSale((TimeAndSaleNative*)nativeEventType, (TimeAndSale)eventType);

    public override unsafe void Release(EventTypeNative* eventType) =>
        ReleaseTimeAndSale(eventType);

    protected override unsafe TimeAndSale Convert(TimeAndSaleNative* eventType) =>
        AssignTimeAndSale(eventType, new TimeAndSale());

    protected override unsafe TimeAndSaleNative* Convert(TimeAndSale eventType)
    {
        var ptr = AllocEventType();
        *ptr = CreateTimeAndSale(eventType);
        return ptr;
    }
}
