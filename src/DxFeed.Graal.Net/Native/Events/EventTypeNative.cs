// <copyright file="EventTypeNative.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Events;

/// <summary>
/// The "base" type for all native events.
/// Contains an <see cref="EventCodeNative"/> associated with one of the managed types.
/// Must be included at the beginning of every native event structure to determine its type.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct EventTypeNative(
    EventCodeNative EventCode,
    StringNative EventSymbol,
    long EventTime)
{
    public static void Release(IntPtr nativeEvent)
    {
        unsafe
        {
            SafeCall(Import.Release(Isolate.CurrentThread, (EventTypeNative*)nativeEvent));
        }
    }

    public static void ReleaseList(IntPtr nativeEventList)
    {
        unsafe
        {
            SafeCall(Import.ReleaseList(Isolate.CurrentThread, (ListNative<EventTypeNative>*)nativeEventList));
        }
    }

    /// <summary>
    /// Releases a native event with the given isolate thread (<c>dxfg_v4_EventType_release</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="nativeEvent">The event to release; <c>null</c> is ignored.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static unsafe void Release(nint thread, EventTypeNative* nativeEvent) =>
        SafeCallOnThread(thread, Import.ReleaseV4(thread, nativeEvent));

    /// <summary>
    /// Releases a native list of events, with its events, with the given isolate thread
    /// (<c>dxfg_v4_event_type_list_release</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="nativeEventList">The list to release; <c>null</c> is ignored.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static unsafe void ReleaseList(nint thread, ListNative<EventTypeNative>* nativeEventList) =>
        SafeCallOnThread(thread, Import.ReleaseListV4(thread, nativeEventList));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            EntryPoint = "dxfg_v4_event_type_list_release")]
        public static extern unsafe int ReleaseListV4(
            nint thread,
            ListNative<EventTypeNative>* eventList);

        [DllImport(
            ImportInfo.DllName,
            EntryPoint = "dxfg_v4_EventType_release")]
        public static extern unsafe int ReleaseV4(
            nint thread,
            EventTypeNative* nativeEvent);

        [DllImport(
            ImportInfo.DllName,
            EntryPoint = "dxfg_CList_EventType_release")]
        public static extern unsafe int ReleaseList(
            nint thread,
            ListNative<EventTypeNative>* eventList);

        [DllImport(
            ImportInfo.DllName,
            EntryPoint = "dxfg_EventType_release")]
        public static extern unsafe int Release(
            nint thread,
            EventTypeNative* nativeEvent);
    }
}
