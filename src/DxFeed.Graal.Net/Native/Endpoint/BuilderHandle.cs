// <copyright file="BuilderHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Api.DXEndpoint;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Endpoint;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class BuilderHandle : JavaHandle
{
    public static BuilderHandle Create() =>
        SafeCall(Import.New(CurrentThread, out var builder), builder);

    public void WithRole(Role role) =>
        SafeCall(Import.WithRole(CurrentThread, this, role));

    public void WithProperty(string key, string value) =>
        SafeCall(Import.WithProperty(CurrentThread, this, key, value));

    public bool SupportsProperty(string key) =>
        SafeCall(Import.SupportsProperty(CurrentThread, this, key, out var supported), supported) != 0;

    public void WithExecutor(InPlaceExecutor executor) =>
        SafeCall(Import.WithExecutor(CurrentThread, this, executor));

    public DXEndpointHandle Build() =>
        SafeCall(Import.Build(CurrentThread, this, out var endpoint), endpoint);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_newBuilder")]
        public static extern int New(nint thread, out BuilderHandle builder);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_Builder_withRole")]
        public static extern int WithRole(
            nint thread,
            BuilderHandle builder,
            Role role);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_DXEndpoint_Builder_withProperty")]
        public static extern int WithProperty(
            nint thread,
            BuilderHandle builder,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string key,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_DXEndpoint_Builder_supportsProperty")]
        public static extern int SupportsProperty(
            nint thread,
            BuilderHandle builder,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string key,
            out int supported);

        // The v4 function replaces the deprecated dxfg_DXEndpoint_Builder_withExecutor: it takes the same builder and
        // executor handles and reports an error the same way (the pending exception of the thread), so SafeCall works.
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_Builder_withExecutor")]
        public static extern int WithExecutor(
            nint thread,
            BuilderHandle builder,
            InPlaceExecutor executor);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_Builder_build")]
        public static extern int Build(
            nint thread,
            BuilderHandle builder,
            out DXEndpointHandle endpoint);
    }
}
