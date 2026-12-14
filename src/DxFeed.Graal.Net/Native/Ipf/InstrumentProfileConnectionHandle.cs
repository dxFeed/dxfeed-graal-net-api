// <copyright file="InstrumentProfileConnectionHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Ipf.Live;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Ipf;

internal sealed class InstrumentProfileConnectionHandle : JavaHandle
{
    public static InstrumentProfileConnectionHandle Create(string address, InstrumentProfileCollectorHandle collector) =>
        SafeCall(Import.CreateConnection(CurrentThread, address, collector, out var result), result);

    public string? GetAddress() =>
        SafeCall(Import.GetAddress(CurrentThread, this, out var result), result);

    public long GetUpdatePeriod() =>
        SafeCall(Import.GetUpdatePeriod(CurrentThread, this, out var result), result);

    public void SetUpdatePeriod(long updatePeriod) =>
        SafeCall(Import.SetUpdatePeriod(CurrentThread, this, updatePeriod));

    public long GetLastModified() =>
        SafeCall(Import.GetLasModified(CurrentThread, this, out var result), result);

    public InstrumentProfileConnection.State GetState() =>
        SafeCall(Import.GetState(CurrentThread, this, out var state), state);

    public void AddStateChangeListener(InstrumentProfileConnectionStateListenerHandle listener) =>
        SafeCall(Import.AddStateChangeListener(CurrentThread, this, listener));

    public void RemoveStateChangeListener(InstrumentProfileConnectionStateListenerHandle listener) =>
        SafeCall(Import.RemoveStateChangeListener(CurrentThread, this, listener));

    public bool WaitUntilCompleted(long timeoutInMs) =>
        SafeCall(Import.WaitUntilCompleted(CurrentThread, this, timeoutInMs, out var completed), completed) != 0;

    public void Start() =>
        SafeCall(Import.Start(CurrentThread, this));

    public new void Close() =>
        SafeCall(Import.Close(CurrentThread, this));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_createConnection")]
        public static extern int CreateConnection(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string address,
            InstrumentProfileCollectorHandle instrumentProfileCollector,
            out InstrumentProfileConnectionHandle ipfConnection);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_getAddress")]
        public static extern int GetAddress(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string? address);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_getUpdatePeriod")]
        public static extern int GetUpdatePeriod(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            out long updatePeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_setUpdatePeriod")]
        public static extern int SetUpdatePeriod(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            long updatePeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_getLastModified")]
        public static extern int GetLasModified(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            out long lastModified);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_start")]
        public static extern int Start(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_close")]
        public static extern int Close(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_getState")]
        public static extern int GetState(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            out InstrumentProfileConnection.State state);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_addStateChangeListener")]
        public static extern int AddStateChangeListener(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            InstrumentProfileConnectionStateListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_removeStateChangeListener")]
        public static extern int RemoveStateChangeListener(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            InstrumentProfileConnectionStateListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileConnection_waitUntilCompleted")]
        public static extern int WaitUntilCompleted(
            nint thread,
            InstrumentProfileConnectionHandle instrumentProfileConnection,
            long timeoutInMs,
            out int completed);
    }
}
