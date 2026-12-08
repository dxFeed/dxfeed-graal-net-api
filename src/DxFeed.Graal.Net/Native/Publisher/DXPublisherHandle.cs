// <copyright file="DXPublisherHandle.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Publisher;

internal sealed unsafe class DXPublisherHandle : JavaHandle
{
    /// <summary>
    /// Publishes events through the deprecated <c>dxfg_DXPublisher_publishEvents</c>.
    /// </summary>
    /// <param name="events">The events to publish.</param>
    public void PublishEventsLegacy(IEnumerable<IEventType> events)
    {
        var eventList = EventMapper.ToNative(events);
        try
        {
            SafeCall(Import.PublishEventsLegacy(CurrentThread, this, eventList));
        }
        finally
        {
            EventMapper.Release(eventList);
        }
    }

    /// <summary>
    /// Publishes events through <c>dxfg_v4_DXPublisher_publishEvents</c>.
    /// </summary>
    /// <param name="events">The events to publish.</param>
    public void PublishEvents(IEnumerable<IEventType> events)
    {
        var eventList = EventMapper.ToNative(events);
        try
        {
            SafeCall(Import.PublishEvents(CurrentThread, this, eventList));
        }
        finally
        {
            EventMapper.Release(eventList);
        }
    }

    /// <summary>
    /// Returns the observable subscription of the publisher for the event type
    /// (<c>dxfg_v4_DXPublisher_getSubscription</c>). Each call returns a new handle to the same Java object.
    /// </summary>
    /// <param name="eventCode">The event type.</param>
    /// <returns>The subscription handle; the caller releases it.</returns>
    public ObservableSubscriptionHandle GetSubscription(EventCodeNative eventCode) =>
        SafeCall(Import.GetSubscription(CurrentThread, this, eventCode, out var subscription), subscription);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            ExactSpelling = true,
            EntryPoint = "dxfg_DXPublisher_publishEvents")]
        public static extern int PublishEventsLegacy(
            nint thread,
            DXPublisherHandle publisherHandle,
            ListNative<EventTypeNative>* events);

        [DllImport(
            ImportInfo.DllName,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXPublisher_publishEvents")]
        public static extern int PublishEvents(
            nint thread,
            DXPublisherHandle publisherHandle,
            ListNative<EventTypeNative>* events);

        [DllImport(
            ImportInfo.DllName,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXPublisher_getSubscription")]
        public static extern int GetSubscription(
            nint thread,
            DXPublisherHandle publisherHandle,
            EventCodeNative eventCode,
            out ObservableSubscriptionHandle subscription);
    }
}
