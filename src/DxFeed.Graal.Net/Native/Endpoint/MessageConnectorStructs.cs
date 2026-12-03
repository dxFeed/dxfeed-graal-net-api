// <copyright file="MessageConnectorStructs.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Native.Endpoint;

/// <summary>
/// The statistics of a message connector (<c>dxfg_v4_message_connector_stats_t</c>): six 64-bit counters.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MessageConnectorStatsNative
{
    public long ReadBytes;
    public long WrittenBytes;
    public long ReadDataRecords;
    public long WrittenDataRecords;
    public long ActiveConnectionCount;
    public long ClosedConnectionCount;
}

/// <summary>
/// The I/O statistics of a message connector (<c>dxfg_v4_message_connector_io_stats_t</c>): twelve 64-bit counters.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MessageConnectorIoStatsNative
{
    public long ReadDataRecords;
    public long WrittenDataRecords;
    public long ReadSubRecords;
    public long WrittenSubRecords;
    public long ReadBytes;
    public long WrittenBytes;
    public long ReadDataLagSumUs;
    public long WrittenDataLagSumUs;
    public long ReadRttSumUs;
    public long WrittenRttSumUs;
    public long ActiveConnectionCount;
    public long ClosedConnectionCount;
}

/// <summary>
/// A connection error (<c>dxfg_v4_connection_error_t</c>), allocated by the native library with its strings
/// and released with <c>dxfg_v4_ConnectionError_release</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ConnectionErrorNative
{
    public long Time;
    public nint Address;
    public int Category;
    public int Dropped;
    public nint ExceptionClassName;
    public nint Message;
    public long Count;
}

/// <summary>
/// A list of pointers as the native library returns it: <c>dxfg_v4_message_connector_list</c> (connector handles)
/// and <c>dxfg_v4_string_list</c> (UTF-8 strings) have this layout.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PointerListNative
{
    public int Size;
    public nint* Elements;
}
