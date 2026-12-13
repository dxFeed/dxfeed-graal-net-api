// <copyright file="SubscriptionNative.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Feed;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.SymbolMappers;

namespace DxFeed.Graal.Net.Native.Subscription;

/// <summary>
/// Native wrapper over the Java <c>com.dxfeed.api.DxFeedSubscription</c> class.
/// The location of the imported functions is in the header files <c>"dxfg_subscription.h"</c>.
/// </summary>
internal sealed unsafe class SubscriptionNative : IDisposable
{
    private readonly object _eventListenerHandleLock = new();

    // Serializes GetSymbols with the calls that change the symbol set: the SDK maps the live Java view of the set
    // (DXFeedSubscription.getSymbols) to a native list, and a concurrent change corrupts the native heap.
    // The calls that raise change handlers under the Java lock of the subscription (adding and removing a change
    // listener, closing, setting the aggregation period or the events batch limit) take it too, so this lock is always taken before the Java one: a handler that reads or
    // changes the symbols while another thread changes them does not deadlock.
    private readonly object _symbolsLock = new();

    // The executor that was set, so that GetExecutor returns the same object; written under _symbolsLock.
    private volatile InPlaceExecutor? _executor;
    private EventListenerHandle* _eventListenerHandle;
    private SubscriptionHandle* _subHandle;
    private bool _disposed;

    public SubscriptionNative(SubscriptionHandle* subHandle) =>
        _subHandle = subHandle;

    ~SubscriptionNative() =>
        ReleaseUnmanagedResources();

    /// <summary>
    /// Creates a subscription that is not attached to any feed (<c>dxfg_v4_DXFeedSubscription_new</c>).
    /// </summary>
    /// <param name="eventCode">The event type.</param>
    /// <returns>The subscription.</returns>
    public static SubscriptionNative CreateSubscription(EventCodeNative eventCode) =>
        new(SubscriptionImport.New(GetCurrentThread(), eventCode));

    /// <summary>
    /// Creates a subscription that is not attached to any feed
    /// (<c>dxfg_v4_DXFeedSubscription_newWithEventTypes</c>).
    /// </summary>
    /// <param name="eventCodes">The event types; must not be empty.</param>
    /// <returns>The subscription.</returns>
    public static SubscriptionNative CreateSubscription(IEnumerable<EventCodeNative> eventCodes) =>
        new(SubscriptionImport.New(GetCurrentThread(), eventCodes));

    /// <summary>
    /// Sets state change listener.
    /// Previously added listener will be removed.
    /// Only one listener allowed in this level.
    /// </summary>
    /// <param name="listenerFunc">Function pointer to the endpoint state change listener.</param>
    public void SetEventListener(EventListenerFunc listenerFunc)
    {
        lock (_eventListenerHandleLock)
        {
            ClearEventListener();
            var thread = GetCurrentThread();
            _eventListenerHandle = SubscriptionImport.CreateEventListener(thread, listenerFunc);
            SubscriptionImport.AddEventListener(thread, _subHandle, _eventListenerHandle);
        }
    }

    /// <summary>
    /// Removes a previously added listener. If no listener was added, nothing happened.
    /// </summary>
    public void ClearEventListener()
    {
        lock (_eventListenerHandleLock)
        {
            if ((nint)_eventListenerHandle == 0)
            {
                return;
            }

            var thread = GetCurrentThread();
            SubscriptionImport.RemoveEventListener(thread, _subHandle, _eventListenerHandle);
            SubscriptionImport.ReleaseEventListener(thread, _eventListenerHandle);
            _eventListenerHandle = (EventListenerHandle*)0;
        }
    }

    /// <summary>
    /// Adds the change listener. If the subscription is open and has symbols, the listener is notified of them
    /// (its <c>symbolsAdded</c> callback) on the calling thread before this method returns.
    /// Adding to a closed subscription does nothing.
    /// </summary>
    /// <param name="listener">The change listener.</param>
    public void AddChangeListener(ChangeListenerHandle listener)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.AddChangeListener(GetCurrentThread(), _subHandle, listener);
        }
    }

    /// <summary>
    /// Removes the change listener. If it was added, it is notified of the removal (its <c>subscriptionClosed</c>
    /// callback) on the calling thread before this method returns.
    /// </summary>
    /// <param name="listener">The change listener.</param>
    public void RemoveChangeListener(ChangeListenerHandle listener)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.RemoveChangeListener(GetCurrentThread(), _subHandle, listener);
        }
    }

    public void AddSymbols(params object[] symbols)
    {
        lock (_symbolsLock)
        {
            if (symbols.Length == 1)
            {
                SubscriptionImport.AddSymbol(GetCurrentThread(), _subHandle, symbols[0]);
            }
            else
            {
                SubscriptionImport.AddSymbols(GetCurrentThread(), _subHandle, symbols);
            }
        }
    }

    public void RemoveSymbol(params object[] symbols)
    {
        lock (_symbolsLock)
        {
            if (symbols.Length == 1)
            {
                SubscriptionImport.RemoveSymbol(GetCurrentThread(), _subHandle, symbols[0]);
            }
            else
            {
                SubscriptionImport.RemoveSymbols(GetCurrentThread(), _subHandle, symbols);
            }
        }
    }

    /// <summary>
    /// Returns a copy of the symbols. It does not run concurrently with a change of the symbols of this subscription
    /// (<see cref="AddSymbols"/>, <see cref="RemoveSymbol"/>, <see cref="SetSymbols"/>, <see cref="SetFromTime"/>,
    /// <see cref="Clear"/>).
    /// </summary>
    /// <returns>The new set of the symbols.</returns>
    public ISet<object> GetSymbols()
    {
        lock (_symbolsLock)
        {
            return new HashSet<object>(SubscriptionImport.GetSymbols(GetCurrentThread(), _subHandle));
        }
    }

    /// <summary>
    /// Returns a copy of the decorated symbols (<c>dxfg_v4_DXFeedSubscription_getDecoratedSymbols</c>), serialized
    /// with the changes of the symbols as <see cref="GetSymbols"/> is.
    /// </summary>
    /// <returns>The new set of the decorated symbols.</returns>
    public ISet<object> GetDecoratedSymbols()
    {
        lock (_symbolsLock)
        {
            return new HashSet<object>(SubscriptionImport.GetDecoratedSymbols(GetCurrentThread(), _subHandle));
        }
    }

    public void SetSymbols(IEnumerable<object> symbols)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.SetSymbols(GetCurrentThread(), _subHandle, symbols);
        }
    }

    /// <summary>
    /// Returns the executor that was set with <see cref="SetExecutor"/>.
    /// </summary>
    /// <returns>The executor, or <c>null</c> if none was set or it was reset.</returns>
    public InPlaceExecutor? GetExecutor() =>
        _executor;

    /// <summary>
    /// Sets the executor of the event notifications (<c>dxfg_v4_DXFeedSubscription_setExecutor</c>) and keeps it.
    /// </summary>
    /// <remarks>
    /// It takes the lock of the symbols, as the calls that may take the Java lock of the subscription do, so a change
    /// handler can call it without a deadlock.
    /// </remarks>
    /// <param name="executor">The executor, or <c>null</c> for the default executor of the attached feed.</param>
    public void SetExecutor(InPlaceExecutor? executor)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.SetExecutor(GetCurrentThread(), _subHandle, executor);
            _executor = executor;
        }
    }

    public TimeSpan GetAggregationPeriod() =>
        SubscriptionImport.GetAggregationPeriod(GetCurrentThread(), _subHandle);

    public void SetAggregationPeriod(TimeSpan aggregationPeriod)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.SetAggregationPeriod(GetCurrentThread(), _subHandle, aggregationPeriod);
        }
    }

    /// <summary>
    /// Returns the from-time of a time series subscription
    /// (<c>dxfg_v4_DXFeedTimeSeriesSubscription_getFromTime</c>).
    /// </summary>
    /// <returns>The time in milliseconds since the Unix epoch.</returns>
    public long GetFromTime() =>
        SubscriptionImport.GetFromTime(GetCurrentThread(), _subHandle);

    /// <summary>
    /// Sets the from-time of a time series subscription (<c>dxfg_v4_DXFeedTimeSeriesSubscription_setFromTime</c>).
    /// </summary>
    /// <param name="fromTime">The time in milliseconds since the Unix epoch.</param>
    public void SetFromTime(long fromTime)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.SetFromTime(GetCurrentThread(), _subHandle, fromTime);
        }
    }

    public void Clear()
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.Clear(GetCurrentThread(), _subHandle);
        }
    }

    public void Attach(FeedNative feedNative) =>
        SubscriptionImport.Attach(GetCurrentThread(), _subHandle, feedNative.GetHandle());

    public void Detach(FeedNative feedNative) =>
        SubscriptionImport.Detach(GetCurrentThread(), _subHandle, feedNative.GetHandle());

    public bool IsClosed() =>
        SubscriptionImport.IsClosed(GetCurrentThread(), _subHandle);

    public void Close()
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.Close(GetCurrentThread(), _subHandle);
        }
    }

    public int GetEventsBatchLimit() =>
        SubscriptionImport.GetEventsBatchLimit(GetCurrentThread(), _subHandle);

    /// <summary>
    /// Returns the number of the events dropped since the subscription was created
    /// (<c>dxfg_v4_DXFeedSubscription_getTotalDroppedEvents</c>).
    /// </summary>
    /// <returns>The number of the dropped events.</returns>
    public long GetTotalDroppedEvents() =>
        SubscriptionImport.GetTotalDroppedEvents(GetCurrentThread(), _subHandle);

    /// <summary>
    /// Returns the aggregation period applied to the delivered events
    /// (<c>dxfg_v4_DXFeedSubscription_getAggregationPeriodInfo</c>).
    /// </summary>
    /// <returns>The period info.</returns>
    public TimePeriodInfo GetAggregationPeriodInfo() =>
        SubscriptionImport.GetAggregationPeriodInfo(GetCurrentThread(), _subHandle);

    public void SetEventsBatchLimit(int eventsBatchLimit)
    {
        lock (_symbolsLock)
        {
            SubscriptionImport.SetEventsBatchLimit(GetCurrentThread(), _subHandle, eventsBatchLimit);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        ReleaseUnmanagedResources();
        GC.SuppressFinalize(this);
        _disposed = true;
    }

    internal SubscriptionHandle* GetHandle() =>
        _subHandle;

    private static nint GetCurrentThread() =>
        IsolateThread.CurrentThread;

    private void ReleaseUnmanagedResources()
    {
        try
        {
            var thread = GetCurrentThread();
            SubscriptionImport.Close(thread, _subHandle);
            SubscriptionImport.Release(thread, _subHandle);
            _subHandle = (SubscriptionHandle*)IntPtr.Zero;

            // Dispose are not generally thread-safe.
            // ReSharper disable once InconsistentlySynchronizedField
            SubscriptionImport.ReleaseEventListener(thread, _eventListenerHandle);

            // Dispose are not generally thread-safe.
            // ReSharper disable once InconsistentlySynchronizedField
            _eventListenerHandle = (EventListenerHandle*)IntPtr.Zero;
        }
        catch (Exception e)
        {
            // ToDo Add a log entry.
            Console.Error.WriteLine($"Exception in {nameof(GetType)} when releasing resource: {e}");
        }
    }

    private static class SubscriptionImport
    {
        public static SubscriptionHandle* New(nint thread, EventCodeNative eventCode)
        {
            ErrorCheck.SafeCall(NativeSubscriptionNew(thread, eventCode, out var subHandle));
            return subHandle;
        }

        public static SubscriptionHandle* New(nint thread, IEnumerable<EventCodeNative> eventCodes)
        {
            var codes = ListNative<EventCodeNative>.Create(eventCodes);
            try
            {
                ErrorCheck.SafeCall(NativeSubscriptionNew(thread, codes, out var subHandle));
                return subHandle;
            }
            finally
            {
                ListNative<EventCodeNative>.Release(codes);
            }
        }

        public static void Release(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeSubscriptionRelease(thread, subHandle));

        public static void Close(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeClose(thread, subHandle));

        public static EventListenerHandle* CreateEventListener(nint thread, EventListenerFunc listenerFunc)
        {
            ErrorCheck.SafeCall(NativeCreateEventListener(thread, listenerFunc, IntPtr.Zero, out var listenerHandle));
            return listenerHandle;
        }

        public static void ReleaseEventListener(nint thread, EventListenerHandle* eventListenerHandle) =>
            ErrorCheck.SafeCall(NativeReleaseEventListener(thread, eventListenerHandle));

        public static void AddEventListener(
            nint thread,
            SubscriptionHandle* subHandle,
            EventListenerHandle* eventListenerHandle) =>
            ErrorCheck.SafeCall(NativeAddEventListener(thread, subHandle, eventListenerHandle));

        public static void RemoveEventListener(
            nint thread,
            SubscriptionHandle* subHandle,
            EventListenerHandle* eventListenerHandle) =>
            ErrorCheck.SafeCall(NativeRemoveEventListener(thread, subHandle, eventListenerHandle));

        public static void AddChangeListener(
            nint thread,
            SubscriptionHandle* subHandle,
            ChangeListenerHandle listener) =>
            ErrorCheck.SafeCall(NativeAddChangeListener(thread, subHandle, listener));

        public static void RemoveChangeListener(
            nint thread,
            SubscriptionHandle* subHandle,
            ChangeListenerHandle listener) =>
            ErrorCheck.SafeCall(NativeRemoveChangeListener(thread, subHandle, listener));

        public static void AddSymbol(nint thread, SubscriptionHandle* subHandle, object symbol) =>
            ErrorCheck.SafeCall(NativeAddSymbol(thread, subHandle, symbol));

        public static void AddSymbols(nint thread, SubscriptionHandle* subHandle, object[] symbol) =>
            ErrorCheck.SafeCall(NativeAddSymbols(thread, subHandle, symbol));

        public static void RemoveSymbol(nint thread, SubscriptionHandle* subHandle, object symbol) =>
            ErrorCheck.SafeCall(NativeRemoveSymbol(thread, subHandle, symbol));

        public static void RemoveSymbols(nint thread, SubscriptionHandle* subHandle, object[] symbol) =>
            ErrorCheck.SafeCall(NativeRemoveSymbols(thread, subHandle, symbol));

        public static IEnumerable<object> GetSymbols(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeGetSymbols(thread, subHandle, out var symbols), symbols);

        public static IEnumerable<object> GetDecoratedSymbols(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeGetDecoratedSymbols(thread, subHandle, out var symbols), symbols);

        public static void SetSymbols(nint thread, SubscriptionHandle* subHandle, IEnumerable<object> symbols) =>
            ErrorCheck.SafeCall(NativeSetSymbols(thread, subHandle, symbols));

        // The marshaling of the handle keeps the executor from being released during the call.
        public static void SetExecutor(nint thread, SubscriptionHandle* subHandle, InPlaceExecutor? executor) =>
            ErrorCheck.SafeCall(
                executor == null
                    ? NativeSetExecutor(thread, subHandle, IntPtr.Zero)
                    : NativeSetExecutor(thread, subHandle, executor));

        public static TimeSpan GetAggregationPeriod(nint thread, SubscriptionHandle* subHandle)
        {
            ErrorCheck.SafeCall(NativeGetAggregationPeriod(thread, subHandle, out var aggregationPeriod));

            return TimeSpan.FromMilliseconds(aggregationPeriod);
        }

        public static void SetAggregationPeriod(
            nint thread,
            SubscriptionHandle* subHandle,
            TimeSpan aggregationPeriod) =>
            ErrorCheck.SafeCall(
                NativeSetAggregationPeriod(thread, subHandle, (long)aggregationPeriod.TotalMilliseconds));

        // The handle of a time series subscription is also its dxfg_v4_time_series_subscription_t.
        public static long GetFromTime(nint thread, SubscriptionHandle* subHandle)
        {
            ErrorCheck.SafeCall(NativeGetFromTime(thread, subHandle, out var fromTime));
            return fromTime;
        }

        public static void SetFromTime(nint thread, SubscriptionHandle* subHandle, long fromTime) =>
            ErrorCheck.SafeCall(NativeSetFromTime(thread, subHandle, fromTime));

        public static void Clear(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeClear(thread, subHandle));

        public static void Attach(nint thread, SubscriptionHandle* subHandle, FeedHandle* feedHandle) =>
            ErrorCheck.SafeCall(NativeAttach(thread, subHandle, feedHandle));

        public static void Detach(nint thread, SubscriptionHandle* subHandle, FeedHandle* feedHandle) =>
            ErrorCheck.SafeCall(NativeDetach(thread, subHandle, feedHandle));

        public static bool IsClosed(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeIsClosed(thread, subHandle, out var closed), closed) != 0;

        public static int GetEventsBatchLimit(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeGetEventsBatchLimit(thread, subHandle, out var limit), limit);

        public static void SetEventsBatchLimit(nint thread, SubscriptionHandle* subHandle, int eventsBatchLimit) =>
            ErrorCheck.SafeCall(NativeSetEventsBatchLimit(thread, subHandle, eventsBatchLimit));

        public static long GetTotalDroppedEvents(nint thread, SubscriptionHandle* subHandle) =>
            ErrorCheck.SafeCall(NativeGetTotalDroppedEvents(thread, subHandle, out var dropped), dropped);

        public static TimePeriodInfo GetAggregationPeriodInfo(nint thread, SubscriptionHandle* subHandle)
        {
            ErrorCheck.SafeCall(NativeGetAggregationPeriodInfo(thread, subHandle, out var min, out var max));
            return TimePeriodInfo.FromMillis(min, max);
        }

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_new")]
        private static extern int NativeSubscriptionNew(
            nint thread,
            EventCodeNative eventCode,
            out SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_newWithEventTypes")]
        private static extern int NativeSubscriptionNew(
            nint thread,
            ListNative<EventCodeNative>* eventCodes,
            out SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        private static extern int NativeSubscriptionRelease(
            nint thread,
            SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_close")]
        private static extern int NativeClose(
            nint thread,
            SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedEventListener_new")]
        private static extern int NativeCreateEventListener(
            nint thread,
            EventListenerFunc listenerFunc,
            nint userData,
            out EventListenerHandle* listenerHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        private static extern int NativeReleaseEventListener(
            nint thread,
            EventListenerHandle* listenerHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_addEventListener")]
        private static extern int NativeAddEventListener(
            nint thread,
            SubscriptionHandle* subHandle,
            EventListenerHandle* listenerHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_removeEventListener")]
        private static extern int NativeRemoveEventListener(
            nint thread,
            SubscriptionHandle* subHandle,
            EventListenerHandle* listenerHandle);

        // The v4 functions take the legacy subscription handle as is: dxfg_v4_subscription_t is a typedef of it.
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_addChangeListener")]
        private static extern int NativeAddChangeListener(
            nint thread,
            SubscriptionHandle* subHandle,
            ChangeListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_removeChangeListener")]
        private static extern int NativeRemoveChangeListener(
            nint thread,
            SubscriptionHandle* subHandle,
            ChangeListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_addSymbol")]
        private static extern int NativeAddSymbol(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_addSymbols")]
        private static extern int NativeAddSymbols(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(ListMarshaler<SymbolMarshaler>))]
            object[] value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_removeSymbol")]
        private static extern int NativeRemoveSymbol(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(SymbolMarshaler))]
            object value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_removeSymbols")]
        private static extern int NativeRemoveSymbols(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(ListMarshaler<SymbolMarshaler>))]
            object[] value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedTimeSeriesSubscription_getFromTime")]
        private static extern int NativeGetFromTime(
            nint thread,
            SubscriptionHandle* subHandle,
            out long fromTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedTimeSeriesSubscription_setFromTime")]
        private static extern int NativeSetFromTime(
            nint thread,
            SubscriptionHandle* subHandle,
            long fromTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_getAggregationPeriodMillis")]
        private static extern int NativeGetAggregationPeriod(
            nint thread,
            SubscriptionHandle* subHandle,
            out long aggregationPeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_setAggregationPeriodMillis")]
        private static extern int NativeSetAggregationPeriod(
            nint thread,
            SubscriptionHandle* subHandle,
            long aggregationPeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_getSymbols")]
        private static extern int NativeGetSymbols(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(ListMarshaler<SymbolMarshaler>))]
            out IEnumerable<object> symbols);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_getDecoratedSymbols")]
        private static extern int NativeGetDecoratedSymbols(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(ListMarshaler<SymbolMarshaler>))]
            out IEnumerable<object> symbols);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_setExecutor")]
        private static extern int NativeSetExecutor(
            nint thread,
            SubscriptionHandle* subHandle,
            InPlaceExecutor executor);

        // The same function with a null executor, which a SafeHandle parameter cannot pass.
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_setExecutor")]
        private static extern int NativeSetExecutor(
            nint thread,
            SubscriptionHandle* subHandle,
            nint executor);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_setSymbols")]
        private static extern int NativeSetSymbols(
            nint thread,
            SubscriptionHandle* subHandle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(ListMarshaler<SymbolMarshaler>))]
            IEnumerable<object> symbols);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_clear")]
        private static extern int NativeClear(
            nint thread,
            SubscriptionHandle* subHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_attach")]
        private static extern int NativeAttach(
            nint thread,
            SubscriptionHandle* subHandle,
            FeedHandle* feedHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_detach")]
        private static extern int NativeDetach(
            nint thread,
            SubscriptionHandle* subHandle,
            FeedHandle* feedHandle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_isClosed")]
        private static extern int NativeIsClosed(
            nint thread,
            SubscriptionHandle* subHandle,
            out int closed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_getEventsBatchLimit")]
        private static extern int NativeGetEventsBatchLimit(
            nint thread,
            SubscriptionHandle* subHandle,
            out int eventsBatchLimit);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_setEventsBatchLimit")]
        private static extern int NativeSetEventsBatchLimit(
            nint thread,
            SubscriptionHandle* subHandle,
            int eventsBatchLimit);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_getTotalDroppedEvents")]
        private static extern int NativeGetTotalDroppedEvents(
            nint thread,
            SubscriptionHandle* subHandle,
            out long droppedEvents);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXFeedSubscription_getAggregationPeriodInfo")]
        private static extern int NativeGetAggregationPeriodInfo(
            nint thread,
            SubscriptionHandle* subHandle,
            out long min,
            out long max);
    }
}
