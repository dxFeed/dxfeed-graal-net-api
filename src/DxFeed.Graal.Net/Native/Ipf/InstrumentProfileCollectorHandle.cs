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
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Ipf;

internal sealed class InstrumentProfileCollectorHandle : JavaHandle
{
    // The native calls do not wait for notifications: the collector notifies its listeners on its own executor.
    private readonly ListenerRegistry<InstrumentProfileUpdateListener, InstrumentProfileUpdateListenerHandle> listeners;

    // The marshaler calls this constructor for the result of NativeCreate.
    public InstrumentProfileCollectorHandle() =>
        listeners = new(
            InstrumentProfileUpdateListenerHandle.Create,
            handle => ErrorCheck.SafeCall(NativeAddUpdateListener(CurrentThread, this, handle)),
            handle => ErrorCheck.SafeCall(NativeRemoveUpdateListener(CurrentThread, this, handle)));

    public static InstrumentProfileCollectorHandle Create() =>
        ErrorCheck.SafeCall(NativeCreate(CurrentThread, out var result), result);

    public long GetLastUpdateTime() =>
        ErrorCheck.SafeCall(NativeGetLastUpdateTime(CurrentThread, this, out var result), result);

    // A single profile goes through the list path as well: unlike the single-profile marshaling, it passes the
    // custom fields of the profile.
    public void UpdateInstrumentProfile(InstrumentProfile ip) =>
        UpdateInstrumentProfiles(new[] { ip }, null);

    public unsafe void UpdateInstrumentProfiles(
        IReadOnlyList<InstrumentProfile> profiles,
        InstrumentProfileGenerationHandle? generation)
    {
        using var list = new NativeProfileList(profiles);

        // An invalid handle is passed as NULL: the profiles get no generation.
        ErrorCheck.SafeCall(NativeUpdateInstrumentProfiles(
            CurrentThread,
            this,
            list.Pointer,
            generation ?? new InstrumentProfileGenerationHandle()));
    }

    public unsafe void RemoveGenerations(IReadOnlyList<InstrumentProfileGenerationHandle> generations)
    {
        // The SDK reads the raw handles, so each one stays referenced until the call returns.
        var referenced = new List<InstrumentProfileGenerationHandle>(generations.Count);
        var list = (JavaObjectHandleListNative*)Marshal.AllocHGlobal(sizeof(JavaObjectHandleListNative));
        list->Size = 0;
        list->Elements = null;
        try
        {
            list->Elements = (nint*)Marshal.AllocHGlobal(sizeof(nint) * Math.Max(1, generations.Count));
            foreach (var generation in generations)
            {
                var added = false;
                generation.DangerousAddRef(ref added);
                if (added)
                {
                    referenced.Add(generation);
                }

                list->Elements[list->Size++] = generation.DangerousGetHandle();
            }

            ErrorCheck.SafeCall(NativeRemoveGenerations(CurrentThread, this, list));
        }
        finally
        {
            Marshal.FreeHGlobal((nint)list->Elements);
            Marshal.FreeHGlobal((nint)list);
            foreach (var generation in referenced)
            {
                generation.DangerousRelease();
            }
        }
    }

    public void SetExecutor(InPlaceExecutor executor) =>
        ErrorCheck.SafeCall(NativeSetExecutor(CurrentThread, this, executor));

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
    public void AddUpdateListener(InstrumentProfileUpdateListener listener) =>
        listeners.Add(listener);

    /// <summary>
    /// Removes the earliest registration of the listener from this collector, if there is one.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void RemoveUpdateListener(InstrumentProfileUpdateListener listener) =>
        listeners.Remove(listener);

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

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_updateInstrumentProfiles")]
    private static extern unsafe int NativeUpdateInstrumentProfiles(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        ListNative<InstrumentProfileNative>* profiles,
        InstrumentProfileGenerationHandle generation);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_removeGenerations")]
    private static extern unsafe int NativeRemoveGenerations(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        JavaObjectHandleListNative* generations);

    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "dxfg_v4_InstrumentProfileCollector_setExecutor")]
    private static extern int NativeSetExecutor(
        nint thread,
        InstrumentProfileCollectorHandle collector,
        InPlaceExecutor executor);

    /// <summary>
    /// A list of Java object handles (<c>dxfg_v4_java_object_handler_list</c>).
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct JavaObjectHandleListNative
    {
        public int Size;
        public nint* Elements;
    }
}
