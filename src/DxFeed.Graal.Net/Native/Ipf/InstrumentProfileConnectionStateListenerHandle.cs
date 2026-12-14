// <copyright file="InstrumentProfileConnectionStateListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Ipf.Live;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Ipf.Live.InstrumentProfileConnection;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Ipf;

/// <summary>
/// The native state change listener of an <see cref="InstrumentProfileConnection"/>
/// (<c>dxfg_v4_ipf_connection_state_change_listener_t</c>). The release of the handle deactivates the native
/// listener: it is not called afterwards, and the release waits for its calls in progress on other threads.
/// </summary>
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class InstrumentProfileConnectionStateListenerHandle : JavaHandle
{
    private static readonly OnStateChangesDelegateType OnStateChangesDelegate = OnStateChanges;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void OnStateChangesDelegateType(nint thread, State oldState, State newState, GCHandle netHandle);

    public static InstrumentProfileConnectionStateListenerHandle Create(StateChangeListener listener) =>
        CreateAndRegisterFinalize(
            listener,
            handle => SafeCall(Import.New(CurrentThread, OnStateChangesDelegate, handle, out var result), result));

    private static void OnStateChanges(nint thread, State oldState, State newState, GCHandle netHandle)
    {
        if (!netHandle.IsAllocated)
        {
            return;
        }

        // An exception must not leave this callback: it would cross the native frame and end the process.
        try
        {
            var listener = netHandle.Target as StateChangeListener;
            listener?.Invoke(oldState, newState);
        }
        catch (Exception e)
        {
            ReportException(e);
        }
    }

    private static void ReportException(Exception e)
    {
        try
        {
            // ToDo Add log entry. The message of the exception is not printed: it may carry data of the application.
            Console.Error.WriteLine(
                $"Exception in user {nameof(InstrumentProfileConnection)}.{nameof(StateChangeListener)}: " +
                $"{e.GetType().FullName}{Environment.NewLine}{e.StackTrace}");
        }
        catch (Exception)
        {
            // Nothing may leave the native callback, not even a failure to write to the standard error.
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_IpfPropertyChangeListener_new")]
        public static extern int New(
            nint thread,
            OnStateChangesDelegateType listener,
            GCHandle netHandle,
            out InstrumentProfileConnectionStateListenerHandle listenerHandle);
    }
}
