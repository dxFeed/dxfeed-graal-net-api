// <copyright file="InstrumentProfileCollectorHandle.cs" company="Devexperts LLC">
// Copyright © 2025 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Ipf.Live;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Ipf;

internal sealed class InstrumentProfileCollectorHandle : JavaHandle
{
    private readonly object listenersLock = new();

    private readonly Dictionary<InstrumentProfileUpdateListener, List<InstrumentProfileUpdateListenerHandle>>
        listeners = new();

    public static InstrumentProfileCollectorHandle Create() =>
        ErrorCheck.SafeCall(NativeCreate(CurrentThread, out var result), result);

    public long GetLastUpdateTime() =>
        ErrorCheck.SafeCall(NativeGetLastUpdateTime(CurrentThread, this, out var result), result);

    public void UpdateInstrumentProfile(InstrumentProfile ip) =>
        ErrorCheck.SafeCall(NativeUpdateInstrumentProfile(CurrentThread, this, ip));

    public IEnumerable<InstrumentProfile> View()
    {
        using var it = ErrorCheck.SafeCall(NativeView(CurrentThread, this, out var view), view);
        return it.ToList();
    }

    /// <summary>
    /// Adds a registration of the listener to this collector. As in Java, every call adds one more registration:
    /// a listener added twice is notified twice until it is removed twice.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void AddUpdateListener(InstrumentProfileUpdateListener listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        // The native calls run under the lock, so the registry always matches the native listeners. They do not wait
        // for notifications: the collector notifies its listeners on its own executor.
        lock (listenersLock)
        {
            var handle = InstrumentProfileUpdateListenerHandle.Create(listener);
            try
            {
                ErrorCheck.SafeCall(NativeAddUpdateListener(CurrentThread, this, handle));
            }
            catch (Exception)
            {
                handle.Dispose();
                throw;
            }

            if (!listeners.TryGetValue(listener, out var handles))
            {
                handles = new List<InstrumentProfileUpdateListenerHandle>();
                listeners.Add(listener, handles);
            }

            handles.Add(handle);
        }
    }

    /// <summary>
    /// Removes the earliest registration of the listener from this collector, if there is one.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void RemoveUpdateListener(InstrumentProfileUpdateListener listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        lock (listenersLock)
        {
            if (!listeners.TryGetValue(listener, out var handles))
            {
                return;
            }

            var handle = handles[0];
            ErrorCheck.SafeCall(NativeRemoveUpdateListener(CurrentThread, this, handle));
            handles.RemoveAt(0);
            if (handles.Count == 0)
            {
                listeners.Remove(listener);
            }

            // A notification already queued still runs: the native listener keeps its own reference to the
            // .NET listener until the Java object is finalized.
            handle.Dispose();
        }
    }

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_new")]
    private static extern int NativeCreate(nint thread, out InstrumentProfileCollectorHandle ipfCollector);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_getLastUpdateTime")]
    private static extern int NativeGetLastUpdateTime(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        out long lastUpdateTime);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_updateInstrumentProfile")]
    private static extern int NativeUpdateInstrumentProfile(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(InstrumentProfileMarshaler))]
        InstrumentProfile ip);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_view")]
    private static extern int NativeView(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        out IterableInstrumentProfileHandle iterableIp);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_addUpdateListener")]
    private static extern int NativeAddUpdateListener(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        InstrumentProfileUpdateListenerHandle listener);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_removeUpdateListener")]
    private static extern int NativeRemoveUpdateListener(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        InstrumentProfileUpdateListenerHandle listener);
}
