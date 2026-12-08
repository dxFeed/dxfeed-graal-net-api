// <copyright file="DXEndpointHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Feed;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Publisher;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Endpoint;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed unsafe class DXEndpointHandle : JavaHandle
{
    public new void Close() =>
        SafeCall(Import.Close(CurrentThread, this));

    public void CloseAndAwaitTermination() =>
        SafeCall(Import.CloseAndAwaitTermination(CurrentThread, this));

    public void SetUser(string user) =>
        SafeCall(Import.SetUser(CurrentThread, this, user));

    public void SetPassword(string password) =>
        SafeCall(Import.SetPassword(CurrentThread, this, password));

    public void Connect(string address) =>
        SafeCall(Import.Connect(CurrentThread, this, address));

    public void Reconnect() =>
        SafeCall(Import.Reconnect(CurrentThread, this));

    public void Disconnect() =>
        SafeCall(Import.Disconnect(CurrentThread, this));

    public void DisconnectAndClear() =>
        SafeCall(Import.DisconnectAndClear(CurrentThread, this));

    public void AwaitProcessed() =>
        SafeCall(Import.AwaitProcessed(CurrentThread, this));

    public void AwaitNotConnected() =>
        SafeCall(Import.AwaitNotConnected(CurrentThread, this));

    public int GetState() =>
        SafeCall(Import.GetState(CurrentThread, this, out var state), state);

    public void AddStateChangeListener(StateChangeListenerHandle listener) =>
        SafeCall(Import.AddStateChangeListener(CurrentThread, this, listener));

    public void RemoveStateChangeListener(StateChangeListenerHandle listener) =>
        SafeCall(Import.RemoveStateChangeListener(CurrentThread, this, listener));

    public FeedHandle* GetFeed()
    {
        SafeCall(Import.GetFeed(CurrentThread, this, out var feed));
        return feed;
    }

    public DXPublisherHandle GetPublisher() =>
        SafeCall(Import.GetPublisher(CurrentThread, this, out var publisher), publisher);

    public void Executor(InPlaceExecutor executor) =>
        SafeCall(Import.Executor(CurrentThread, this, executor));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_close")]
        public static extern int Close(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_closeAndAwaitTermination")]
        public static extern int CloseAndAwaitTermination(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_DXEndpoint_user")]
        public static extern int SetUser(
            nint thread,
            DXEndpointHandle endpoint,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string user);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_DXEndpoint_password")]
        public static extern int SetPassword(
            nint thread,
            DXEndpointHandle endpoint,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string password);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_DXEndpoint_connect")]
        public static extern int Connect(
            nint thread,
            DXEndpointHandle endpoint,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string address);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_reconnect")]
        public static extern int Reconnect(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_disconnect")]
        public static extern int Disconnect(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_disconnectAndClear")]
        public static extern int DisconnectAndClear(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_awaitProcessed")]
        public static extern int AwaitProcessed(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_awaitNotConnected")]
        public static extern int AwaitNotConnected(
            nint thread,
            DXEndpointHandle endpoint);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_getState")]
        public static extern int GetState(
            nint thread,
            DXEndpointHandle endpoint,
            out int state);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_addStateChangeListener")]
        public static extern int AddStateChangeListener(
            nint thread,
            DXEndpointHandle endpoint,
            StateChangeListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_removeStateChangeListener")]
        public static extern int RemoveStateChangeListener(
            nint thread,
            DXEndpointHandle endpoint,
            StateChangeListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_getFeed")]
        public static extern int GetFeed(
            nint thread,
            DXEndpointHandle endpoint,
            out FeedHandle* feed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_getPublisher")]
        public static extern int GetPublisher(
            nint thread,
            DXEndpointHandle endpoint,
            out DXPublisherHandle publisher);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_DXEndpoint_executor")]
        public static extern int Executor(
            nint thread,
            DXEndpointHandle endpoint,
            InPlaceExecutor executor);
    }
}
