// <copyright file="MessageConnectorNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Endpoint;

/// <summary>
/// Reads the message connectors of an endpoint and their connection errors (<c>dxfg_v4_message_connector.h</c>)
/// into snapshots. Every function takes the isolate thread to call on: the thread of the caller,
/// or the thread a connector listener is called on.
/// </summary>
internal static unsafe class MessageConnectorNative
{
    private static readonly long MinUnixTimeMs = DateTimeOffset.MinValue.ToUnixTimeMilliseconds();
    private static readonly long MaxUnixTimeMs = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

    /// <summary>
    /// Reads the snapshots of the current connectors of the endpoint, in the order the native library lists them.
    /// The native list and its handles are released before the call returns.
    /// </summary>
    /// <param name="thread">The isolate thread to call on.</param>
    /// <param name="endpoint">The endpoint.</param>
    /// <param name="withIoStatistics">Whether to read the I/O statistics; they are <c>null</c> otherwise.</param>
    /// <param name="withLastError">Whether to read the last connection errors; they are <c>null</c> otherwise.</param>
    /// <returns>The snapshots; an empty list for an endpoint without connectors.</returns>
    /// <exception cref="ErrorHandling.JavaException">If a native call failed.</exception>
    public static List<MessageConnectorInfo> GetConnectors(
        nint thread,
        DXEndpointHandle endpoint,
        bool withIoStatistics,
        bool withLastError)
    {
        GlossaryNative.Check(thread, Import.GetConnectors(thread, endpoint, out var list));
        if (list == null)
        {
            return new List<MessageConnectorInfo>();
        }

        try
        {
            var connectors = new List<MessageConnectorInfo>(list->Size);
            for (var i = 0; i < list->Size; ++i)
            {
                connectors.Add(ReadConnector(thread, list->Elements[i], withIoStatistics, withLastError));
            }

            return connectors;
        }
        finally
        {
            GlossaryNative.Check(thread, Import.ReleaseConnectorList(thread, list));
        }
    }

    /// <summary>
    /// Reads the snapshot of a connector. The handle is not released: it belongs to a list or to a listener call.
    /// </summary>
    /// <param name="thread">The isolate thread to call on.</param>
    /// <param name="connector">The connector handle.</param>
    /// <param name="withIoStatistics">Whether to read the I/O statistics; they are <c>null</c> otherwise.</param>
    /// <param name="withLastError">Whether to read the last connection error; it is <c>null</c> otherwise.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="ErrorHandling.JavaException">If a native call failed.</exception>
    public static MessageConnectorInfo ReadConnector(
        nint thread,
        nint connector,
        bool withIoStatistics,
        bool withLastError)
    {
        var name = GlossaryNative.TakeString(thread, Import.GetName(thread, connector, out var namePtr), namePtr);
        GlossaryNative.Check(thread, Import.GetKind(thread, connector, out var kind));
        var address = GlossaryNative.TakeString(
            thread,
            Import.GetAddress(thread, connector, out var addressPtr),
            addressPtr);
        var currentAddresses = GetCurrentAddresses(thread, connector);
        GlossaryNative.Check(thread, Import.GetState(thread, connector, out var state));
        GlossaryNative.Check(thread, Import.IsActive(thread, connector, out var active));
        GlossaryNative.Check(thread, Import.GetConnectionCount(thread, connector, out var connectionCount));
        GlossaryNative.Check(thread, Import.GetClosedConnectionCount(thread, connector, out var closedCount));
        GlossaryNative.Check(thread, Import.GetStatistics(thread, connector, out var stats));

        MessageConnectorIoStatistics? ioStatistics = null;
        if (withIoStatistics)
        {
            GlossaryNative.Check(thread, Import.GetIoStatistics(thread, connector, out var ioStats));
            ioStatistics = ToIoStatistics(ioStats);
        }

        ConnectionError? lastError = null;
        if (withLastError)
        {
            var status = Import.GetLastError(thread, connector, out var error);
            lastError = TakeConnectionError(thread, status, error);
        }

        return new MessageConnectorInfo(
            name,
            ToKind(kind),
            address,
            currentAddresses,
            ToState(state),
            active != 0,
            connectionCount,
            closedCount,
            ToStatistics(stats),
            ioStatistics,
            lastError);
    }

    /// <summary>
    /// Reads the newest connection error of the endpoint.
    /// </summary>
    /// <param name="thread">The isolate thread to call on.</param>
    /// <param name="endpoint">The endpoint.</param>
    /// <returns>The error, or <c>null</c> when the endpoint has had none.</returns>
    /// <exception cref="ErrorHandling.JavaException">If a native call failed.</exception>
    public static ConnectionError? GetLastConnectionError(nint thread, DXEndpointHandle endpoint)
    {
        var status = Import.GetLastConnectionError(thread, endpoint, out var error);
        return TakeConnectionError(thread, status, error);
    }

    /// <summary>
    /// Maps a native connector kind; an unknown value is <see cref="MessageConnectorKind.Other"/>.
    /// </summary>
    /// <param name="kind">The native value.</param>
    /// <returns>The kind.</returns>
    internal static MessageConnectorKind ToKind(int kind) =>
        kind switch
        {
            (int)MessageConnectorKind.ClientSocket => MessageConnectorKind.ClientSocket,
            (int)MessageConnectorKind.ServerSocket => MessageConnectorKind.ServerSocket,
            _ => MessageConnectorKind.Other,
        };

    /// <summary>
    /// Maps a native connector state; an unknown value is <see cref="MessageConnectorState.Disconnected"/>.
    /// </summary>
    /// <param name="state">The native value.</param>
    /// <returns>The state.</returns>
    internal static MessageConnectorState ToState(int state) =>
        state switch
        {
            (int)MessageConnectorState.Connecting => MessageConnectorState.Connecting,
            (int)MessageConnectorState.Connected => MessageConnectorState.Connected,
            _ => MessageConnectorState.Disconnected,
        };

    /// <summary>
    /// Maps a native error category; an unknown value is <see cref="ConnectionErrorCategory.Other"/>.
    /// </summary>
    /// <param name="category">The native value.</param>
    /// <returns>The category.</returns>
    internal static ConnectionErrorCategory ToCategory(int category) =>
        category switch
        {
            >= (int)ConnectionErrorCategory.Other and <= (int)ConnectionErrorCategory.Io =>
                (ConnectionErrorCategory)category,
            _ => ConnectionErrorCategory.Other,
        };

    /// <summary>
    /// Converts milliseconds since the epoch to a UTC time, clamped to the range of <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="unixTimeMs">The milliseconds since the epoch.</param>
    /// <returns>The time.</returns>
    internal static DateTimeOffset ToTime(long unixTimeMs) =>
        DateTimeOffset.FromUnixTimeMilliseconds(Math.Min(Math.Max(unixTimeMs, MinUnixTimeMs), MaxUnixTimeMs));

    internal static MessageConnectorStatistics ToStatistics(in MessageConnectorStatsNative stats) =>
        new(
            stats.ReadBytes,
            stats.WrittenBytes,
            stats.ReadDataRecords,
            stats.WrittenDataRecords,
            stats.ActiveConnectionCount,
            stats.ClosedConnectionCount);

    internal static MessageConnectorIoStatistics ToIoStatistics(in MessageConnectorIoStatsNative stats) =>
        new(
            stats.ReadDataRecords,
            stats.WrittenDataRecords,
            stats.ReadSubRecords,
            stats.WrittenSubRecords,
            stats.ReadBytes,
            stats.WrittenBytes,
            stats.ReadDataLagSumUs,
            stats.WrittenDataLagSumUs,
            stats.ReadRttSumUs,
            stats.WrittenRttSumUs,
            stats.ActiveConnectionCount,
            stats.ClosedConnectionCount);

    /// <summary>
    /// Copies a native connection error; its strings are copied, nothing is released.
    /// </summary>
    /// <param name="error">The native error.</param>
    /// <returns>The copy.</returns>
    internal static ConnectionError ToConnectionError(in ConnectionErrorNative error) =>
        new(
            ToTime(error.Time),
            Utf8StringMarshaler.PtrToStringUTF8(error.Address) ?? string.Empty,
            ToCategory(error.Category),
            error.Dropped != 0,
            Utf8StringMarshaler.PtrToStringUTF8(error.ExceptionClassName),
            Utf8StringMarshaler.PtrToStringUTF8(error.Message),
            error.Count);

    private static ConnectionError? TakeConnectionError(nint thread, int status, ConnectionErrorNative* error)
    {
        GlossaryNative.Check(thread, status);
        if (error == null)
        {
            return null;
        }

        try
        {
            return ToConnectionError(*error);
        }
        finally
        {
            GlossaryNative.Check(thread, Import.ReleaseConnectionError(thread, error));
        }
    }

    private static IReadOnlyList<string> GetCurrentAddresses(nint thread, nint connector)
    {
        GlossaryNative.Check(thread, Import.GetCurrentAddresses(thread, connector, out var list));
        try
        {
            if (list == null || list->Size == 0)
            {
                return Array.Empty<string>();
            }

            var addresses = new string[list->Size];
            for (var i = 0; i < list->Size; ++i)
            {
                addresses[i] = Utf8StringMarshaler.PtrToStringUTF8(list->Elements[i]) ?? string.Empty;
            }

            // A snapshot is passed to every listener, so the array must not be castable and changeable.
            return Array.AsReadOnly(addresses);
        }
        finally
        {
            if (list != null)
            {
                GlossaryNative.Check(thread, Import.ReleaseStringList(thread, list));
            }
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_getConnectors")]
        public static extern int GetConnectors(
            nint thread,
            DXEndpointHandle endpoint,
            out PointerListNative* connectors);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_message_connector_list_release")]
        public static extern int ReleaseConnectorList(nint thread, PointerListNative* connectors);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getName")]
        public static extern int GetName(nint thread, nint connector, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getKind")]
        public static extern int GetKind(nint thread, nint connector, out int kind);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getAddress")]
        public static extern int GetAddress(nint thread, nint connector, out nint address);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getCurrentAddresses")]
        public static extern int GetCurrentAddresses(nint thread, nint connector, out PointerListNative* addresses);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_string_list_release")]
        public static extern int ReleaseStringList(nint thread, PointerListNative* list);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getState")]
        public static extern int GetState(nint thread, nint connector, out int state);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_isActive")]
        public static extern int IsActive(nint thread, nint connector, out int active);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getConnectionCount")]
        public static extern int GetConnectionCount(nint thread, nint connector, out int count);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getClosedConnectionCount")]
        public static extern int GetClosedConnectionCount(nint thread, nint connector, out long count);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getStatistics")]
        public static extern int GetStatistics(nint thread, nint connector, out MessageConnectorStatsNative stats);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getIoStatistics")]
        public static extern int GetIoStatistics(nint thread, nint connector, out MessageConnectorIoStatsNative stats);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnector_getLastError")]
        public static extern int GetLastError(nint thread, nint connector, out ConnectionErrorNative* error);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_getLastConnectionError")]
        public static extern int GetLastConnectionError(
            nint thread,
            DXEndpointHandle endpoint,
            out ConnectionErrorNative* error);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ConnectionError_release")]
        public static extern int ReleaseConnectionError(nint thread, ConnectionErrorNative* error);
    }
}
