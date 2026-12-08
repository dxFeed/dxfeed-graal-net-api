// <copyright file="FeedNative.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Promise;
using DxFeed.Graal.Net.Native.Subscription;
using DxFeed.Graal.Net.Native.SymbolMappers;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Feed;

/// <summary>
/// Native wrapper over the Java <c>com.dxfeed.api.DXFeed</c> class.
/// The location of the imported functions is in the header files <c>"dxfg_feed.h"</c>.
/// </summary>
internal sealed unsafe class FeedNative
{
    private readonly FeedHandle* _feedHandle;

    public FeedNative(FeedHandle* feedHandle) =>
        _feedHandle = feedHandle;

    // ToDo Delete all CreateSubscription method from this class, subscription must be creates only in SubscriptionNative.
    public SubscriptionNative CreateSubscription(EventCodeNative eventCode) =>
        new(FeedImport.CreateSubscription(GetCurrentThread(), _feedHandle, eventCode));

    public SubscriptionNative CreateSubscription(IEnumerable<EventCodeNative> eventCodes) =>
        new(FeedImport.CreateSubscription(GetCurrentThread(), _feedHandle, eventCodes));

    /// <summary>
    /// Creates a time series subscription attached to this feed (<c>dxfg_v4_DXFeed_createTimeSeriesSubscription</c>).
    /// </summary>
    /// <param name="eventCode">The time series event type.</param>
    /// <returns>The subscription.</returns>
    public SubscriptionNative CreateTimeSeriesSubscription(EventCodeNative eventCode) =>
        new(FeedImport.CreateTimeSeriesSubscription(GetCurrentThread(), _feedHandle, eventCode));

    /// <summary>
    /// Creates a time series subscription attached to this feed
    /// (<c>dxfg_v4_DXFeed_createTimeSeriesSubscriptionWithEventTypes</c>).
    /// </summary>
    /// <param name="eventCodes">The time series event types; must not be empty.</param>
    /// <returns>The subscription.</returns>
    public SubscriptionNative CreateTimeSeriesSubscription(IEnumerable<EventCodeNative> eventCodes) =>
        new(FeedImport.CreateTimeSeriesSubscription(GetCurrentThread(), _feedHandle, eventCodes));

    public void AttachSubscription(SubscriptionNative subscriptionNative) =>
        FeedImport.AttachSubscription(GetCurrentThread(), _feedHandle, subscriptionNative.GetHandle());

    public void DetachSubscription(SubscriptionNative subscriptionNative) =>
        FeedImport.DetachSubscription(GetCurrentThread(), _feedHandle, subscriptionNative.GetHandle());

    public void DetachSubscriptionAndClear(SubscriptionNative subscriptionNative) =>
        FeedImport.DetachSubscriptionAndClear(GetCurrentThread(), _feedHandle, subscriptionNative.GetHandle());

    public T GetLastEvent<T>(T e)
        where T : ILastingEvent
    {
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var handle = GetLastEventIfSubscribed(eventCode, e.EventSymbol!);
        if (handle == null)
        {
            return e;
        }

        try
        {
            EventMapper.FillFromNative(handle, e);
            return e;
        }
        finally
        {
            EventTypeNative.Release((IntPtr)handle);
        }
    }

    public IList<T> GetLastEvents<T>(IList<T> events)
        where T : ILastingEvent
    {
        foreach (var e in events)
        {
            GetLastEvent(e);
        }

        return events;
    }

    public T? GetLastEventIfSubscribed<T>(object symbol)
        where T : ILastingEvent
    {
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var handle = FeedImport.GetLastEventIfSubscribed(GetCurrentThread(), _feedHandle, eventCode, symbol);
        if (handle == null)
        {
            return default;
        }

        try
        {
            return (T?)EventMapper.FromNative(handle);
        }
        finally
        {
            EventTypeNative.Release((IntPtr)handle);
        }
    }

    public IList<T> GetIndexedEventsIfSubscribed<T>(object symbol, IndexedEventSource source)
        where T : IIndexedEvent
    {
        var thread = GetCurrentThread();
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var status = FeedImport.GetIndexedEventsIfSubscribed(
            thread,
            _feedHandle,
            eventCode,
            symbol,
            source.Name,
            out var list);
        SafeCall(status);
        return EventMapper.TakeList<T>(thread, list);
    }

    public IList<T> GetTimeSeriesIfSubscribed<T>(object symbol, long fromTime, long toTime)
        where T : ITimeSeriesEvent
    {
        var thread = GetCurrentThread();
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var status = FeedImport.GetTimeSeriesIfSubscribed(
            thread,
            _feedHandle,
            eventCode,
            symbol,
            fromTime,
            toTime,
            out var list);
        SafeCall(status);
        return EventMapper.TakeList<T>(thread, list);
    }

    public Task<T> GetLastEventAsync<T>(object symbol, CancellationToken token)
        where T : ILastingEvent
    {
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        SafeCall(FeedImport.GetLastEventPromise(GetCurrentThread(), _feedHandle, eventCode, symbol, out var promise));
        return PromiseAwaiter.AwaitEventAsync<T>(promise, token);
    }

    public Task<List<T>> GetTimeSeriesAsync<T>(object symbol, long from, long to, CancellationToken token)
        where T : ITimeSeriesEvent
    {
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var status = FeedImport.GetTimeSeriesPromise(
            GetCurrentThread(),
            _feedHandle,
            eventCode,
            symbol,
            from,
            to,
            out var promise);
        SafeCall(status);
        return PromiseAwaiter.AwaitEventListAsync<T>(promise, token);
    }

    public Task<T[]> GetLastEventsAsync<T>(object[] symbols, CancellationToken token)
        where T : ILastingEvent
    {
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var status = FeedImport.GetLastEventsPromises(
            GetCurrentThread(),
            _feedHandle,
            eventCode,
            symbols,
            out var promises);
        SafeCall(status);
        return PromiseAwaiter.AwaitEventsAsync<T>(promises, token);
    }

    public Task<List<T>> GetIndexedEventsAsync<T>(object symbol, IndexedEventSource source, CancellationToken token)
        where T : IIndexedEvent
    {
        var eventCode = EventCodeAttribute.GetEventCode(typeof(T));
        var status = FeedImport.GetIndexedEventsPromise(
            GetCurrentThread(),
            _feedHandle,
            eventCode,
            symbol,
            source,
            out var promise);
        SafeCall(status);
        return PromiseAwaiter.AwaitEventListAsync<T>(promise, token);
    }

    internal FeedHandle* GetHandle() =>
        _feedHandle;

    private static nint GetCurrentThread() =>
        Isolate.CurrentThread;

    private EventTypeNative* GetLastEventIfSubscribed(EventCodeNative eventCode, object symbol) =>
        FeedImport.GetLastEventIfSubscribed(GetCurrentThread(), _feedHandle, eventCode, symbol);

    /// <summary>
    /// Contains imported functions from native code.
    /// </summary>
    private static class FeedImport
    {
        // Errors were never checked here: an error returns null as before and clears the exception of the thread.
        public static EventTypeNative* GetLastEventIfSubscribed(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            object symbol) =>
            TryCall(NativeGetLastEventIfSubscribed(thread, feedHandle, eventCode, symbol, out var eventType))
                ? eventType
                : null;

        public static SubscriptionHandle* CreateSubscription(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode)
        {
            SafeCall(NativeCreateSubscription(thread, feedHandle, eventCode, out var subHandle));
            return subHandle;
        }

        public static SubscriptionHandle* CreateSubscription(
            nint thread,
            FeedHandle* feedHandle,
            IEnumerable<EventCodeNative> eventCodes)
        {
            var codes = ListNative<EventCodeNative>.Create(eventCodes);
            try
            {
                SafeCall(NativeCreateSubscription(thread, feedHandle, codes, out var subHandle));
                return subHandle;
            }
            finally
            {
                ListNative<EventCodeNative>.Release(codes);
            }
        }

        // A dxfg_v4_time_series_subscription_t starts with its dxfg_v4_subscription_t, so the handle of a time series
        // subscription is used as a SubscriptionHandle.
        public static SubscriptionHandle* CreateTimeSeriesSubscription(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode)
        {
            SafeCall(NativeCreateTimeSeriesSubscription(thread, feedHandle, eventCode, out var subHandle));
            return subHandle;
        }

        public static SubscriptionHandle* CreateTimeSeriesSubscription(
            nint thread,
            FeedHandle* feedHandle,
            IEnumerable<EventCodeNative> eventCodes)
        {
            var codes = ListNative<EventCodeNative>.Create(eventCodes);
            try
            {
                SafeCall(NativeCreateTimeSeriesSubscription(thread, feedHandle, codes, out var subHandle));
                return subHandle;
            }
            finally
            {
                ListNative<EventCodeNative>.Release(codes);
            }
        }

        // The v4 functions take the legacy handles as is: dxfg_v4_feed_t and dxfg_v4_subscription_t are typedefs of
        // them. Attaching an attached subscription and detaching one that is not attached do nothing.
        public static void AttachSubscription(
            nint thread,
            FeedHandle* feedHandle,
            SubscriptionHandle* subHandle) =>
            SafeCall(NativeAttachSubscription(thread, feedHandle, subHandle));

        public static void DetachSubscription(
            nint thread,
            FeedHandle* feedHandle,
            SubscriptionHandle* subHandle) =>
            SafeCall(NativeDetachSubscription(thread, feedHandle, subHandle));

        public static void DetachSubscriptionAndClear(
            nint thread,
            FeedHandle* feedHandle,
            SubscriptionHandle* subHandle) =>
            SafeCall(NativeDetachSubscriptionAndClear(thread, feedHandle, subHandle));

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_DXFeed_getIndexedEventsIfSubscribed")]
        public static extern int GetIndexedEventsIfSubscribed(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string source,
            out ListNative<EventTypeNative>* events);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_getTimeSeriesIfSubscribed")]
        public static extern int GetTimeSeriesIfSubscribed(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            long fromTime,
            long toTime,
            out ListNative<EventTypeNative>* events);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_getTimeSeriesPromise")]
        public static extern int GetTimeSeriesPromise(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            long fromTime,
            long toTime,
            out nint promise);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_getLastEventPromise")]
        public static extern int GetLastEventPromise(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            out nint promise);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_getLastEventsPromises")]
        public static extern int GetLastEventsPromises(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(ListMarshaler<SymbolMarshaler>))]
            object[] symbols,
            out ListNative<JavaObjectHandle>* promises);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_getIndexedEventsPromise")]
        public static extern int GetIndexedEventsPromise(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(IndexedEventSourceMarshaller))]
            IndexedEventSource source,
            out nint promise);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_getLastEventIfSubscribed")]
        private static extern int NativeGetLastEventIfSubscribed(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCodes,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object symbol,
            out EventTypeNative* eventType);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_createSubscription")]
        private static extern int NativeCreateSubscription(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            out SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_createSubscriptionWithEventTypes")]
        private static extern int NativeCreateSubscription(
            nint thread,
            FeedHandle* feedHandle,
            ListNative<EventCodeNative>* eventCodes,
            out SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_createTimeSeriesSubscription")]
        private static extern int NativeCreateTimeSeriesSubscription(
            nint thread,
            FeedHandle* feedHandle,
            EventCodeNative eventCode,
            out SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_createTimeSeriesSubscriptionWithEventTypes")]
        private static extern int NativeCreateTimeSeriesSubscription(
            nint thread,
            FeedHandle* feedHandle,
            ListNative<EventCodeNative>* eventCodes,
            out SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_attachSubscription")]
        private static extern int NativeAttachSubscription(
            nint thread,
            FeedHandle* feedHandle,
            SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_detachSubscription")]
        private static extern int NativeDetachSubscription(
            nint thread,
            FeedHandle* feedHandle,
            SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeed_detachSubscriptionAndClear")]
        private static extern int NativeDetachSubscriptionAndClear(
            nint thread,
            FeedHandle* feedHandle,
            SubscriptionHandle* subHandle);
    }
}
