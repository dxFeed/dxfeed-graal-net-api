// <copyright file="HistoryEndpointBuilderHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using System.Threading;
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
    /// The first version of the Graal Native SDK with the timeouts of the endpoint and the request that can be
    /// cancelled. The SDK has no feature name for them.
    /// </summary>
    public const string RequestControlSinceVersion = "3.21.0";

    // The answer of the library, which does not change while the process runs.
    private static readonly Lazy<bool> LibraryHasRequestControl =
        new(() => HasRequestControl(AskLibrary), LazyThreadSafetyMode.PublicationOnly);

    /// <summary>
    /// Throws when the library has neither the timeouts of the endpoint nor the request that can be cancelled:
    /// <see cref="WithConnectTimeout"/>, <see cref="WithReadTimeout"/> and
    /// <see cref="HistoryEndpointHandle.GetTimeSeriesAsync{TE}"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">If the library is older than
    /// <see cref="RequestControlSinceVersion"/>.</exception>
    public static void RequireRequestControl()
    {
        if (!LibraryHasRequestControl.Value)
        {
            throw RequestControlNotSupported();
        }
    }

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
    /// Sets the timeout of the connection to the service.
    /// </summary>
    /// <param name="milliseconds">The timeout; <c>0</c> for no timeout.</param>
    public void WithConnectTimeout(int milliseconds) =>
        SafeCall(Import.WithConnectTimeout(CurrentThread, this, milliseconds));

    /// <summary>
    /// Sets the timeout of each read of the response.
    /// </summary>
    /// <param name="milliseconds">The timeout; <c>0</c> for no timeout.</param>
    public void WithReadTimeout(int milliseconds) =>
        SafeCall(Import.WithReadTimeout(CurrentThread, this, milliseconds));

    /// <summary>
    /// Creates an endpoint with the current settings of this builder.
    /// </summary>
    /// <returns>The endpoint.</returns>
    public HistoryEndpointHandle Build() =>
        SafeCall(Import.Build(CurrentThread, this, out var endpoint), endpoint);

    /// <summary>
    /// Returns whether the probe finds the functions of <see cref="RequireRequestControl()"/>.
    /// </summary>
    /// <param name="probe">Calls one of the functions; its <see cref="EntryPointNotFoundException"/> means a library
    /// without them.</param>
    /// <returns><c>true</c> if the functions may be called.</returns>
    internal static bool HasRequestControl(Action probe)
    {
        try
        {
            probe();
            return true;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// Creates the exception of <see cref="RequireRequestControl()"/>.
    /// </summary>
    /// <returns>The exception.</returns>
    internal static NotSupportedException RequestControlNotSupported() =>
        new("The Graal Native SDK library has no timeouts and no cancellation of the history requests: " +
            $"version {RequestControlSinceVersion} or later is needed.");

    // All the functions came in the same version, so one of them answers for the others.
    private static void AskLibrary()
    {
        using var builder = Create();
        builder.WithConnectTimeout(0);
    }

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
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withConnectTimeout")]
        public static extern int WithConnectTimeout(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            int timeoutInMilliseconds);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_HistoryEndpoint_Builder_withReadTimeout")]
        public static extern int WithReadTimeout(
            nint thread,
            HistoryEndpointBuilderHandle builder,
            int timeoutInMilliseconds);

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
