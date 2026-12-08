// <copyright file="HistoryEndpointBuilderHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.CandleWebService;

/// <summary>
/// The handle of a builder of history endpoints (<c>dxfg_v4_history_endpoint_builder_t</c>).
/// It holds the credentials that were set on it, so it is never shown to the user.
/// Every method throws <see cref="ErrorHandling.JavaException"/> if the native call failed.
/// </summary>
internal sealed class HistoryEndpointBuilderHandle : JavaHandle
{
    /// <summary>
    /// Creates a builder with the default settings of the SDK: the zip compression and the binary format.
    /// </summary>
    /// <returns>The builder.</returns>
    public static HistoryEndpointBuilderHandle Create() =>
        SafeCall(Import.NewBuilder(CurrentThread, out var builder), builder);

    public void WithAddress(string address) =>
        SafeCall(Import.WithAddress(CurrentThread, this, address));

    public void WithUserName(string userName) =>
        SafeCall(Import.WithUserName(CurrentThread, this, userName));

    public void WithPassword(string password) =>
        SafeCall(Import.WithPassword(CurrentThread, this, password));

    public void WithAuthToken(string authToken) =>
        SafeCall(Import.WithAuthToken(CurrentThread, this, authToken));

    public void WithCompression(int compression) =>
        SafeCall(Import.WithCompression(CurrentThread, this, compression));

    public void WithFormat(int format) =>
        SafeCall(Import.WithFormat(CurrentThread, this, format));

    /// <summary>
    /// Creates an endpoint with the current settings of this builder.
    /// </summary>
    /// <returns>The endpoint.</returns>
    public HistoryEndpointHandle Build() =>
        SafeCall(Import.Build(CurrentThread, this, out var endpoint), endpoint);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_newBuilder")]
        public static extern int NewBuilder(nint thread, out HistoryEndpointBuilderHandle builder);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withAddress")]
        public static extern int WithAddress(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string address);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withUserName")]
        public static extern int WithUserName(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string userName);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withPassword")]
        public static extern int WithPassword(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string password);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withAuthToken")]
        public static extern int WithAuthToken(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withCompression")]
        public static extern int WithCompression(nint thread, HistoryEndpointBuilderHandle builder, int compression);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withFormat")]
        public static extern int WithFormat(nint thread, HistoryEndpointBuilderHandle builder, int format);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_build")]
        public static extern int Build(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            out HistoryEndpointHandle endpoint);
    }
}
