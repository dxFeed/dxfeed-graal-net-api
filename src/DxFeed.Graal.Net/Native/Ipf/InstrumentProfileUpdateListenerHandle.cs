// <copyright file="InstrumentProfileUpdateListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Ipf.Live;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Ipf;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class InstrumentProfileUpdateListenerHandle : JavaHandle
{
    private static readonly Delegate OnUpdateDelegate = new OnUpdateDelegateType(OnUpdate);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void OnUpdateDelegateType(nint thread, nint iterator, GCHandle netHandle);

    public static InstrumentProfileUpdateListenerHandle Create(InstrumentProfileUpdateListener listener) =>
        CreateAndRegisterFinalize(
            listener,
            handle => SafeCall(Import.New(CurrentThread, OnUpdateDelegate, handle, out var result), result));

    private static void OnUpdate(nint thread, nint iterator, GCHandle netHandle)
    {
        if (!netHandle.IsAllocated)
        {
            return;
        }

        // An exception must not leave this callback: it would cross the native frame and end the process.
        try
        {
            using var it = new IterableInstrumentProfileHandle(iterator, false);
            var listener = netHandle.Target as InstrumentProfileUpdateListener;
            listener?.Invoke(it.ToList());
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
                $"Exception in user {nameof(InstrumentProfileUpdateListener)}: {e.GetType().FullName}" +
                $"{Environment.NewLine}{e.StackTrace}");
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
            EntryPoint = "dxfg_v4_InstrumentProfileUpdateListener_new")]
        public static extern int New(
            nint thread,
            Delegate listener,
            GCHandle netHandle,
            out InstrumentProfileUpdateListenerHandle listenerHandle);
    }
}
