// <copyright file="RuntimeStatisticsNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Native.Features;

/// <summary>
/// The native struct of the runtime statistics (<c>dxfg_v4_runtime_stats_t</c>): 18 values of 8 bytes in the order
/// of the C header. The layout of the C struct does not change; new values come with a new function.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct RuntimeStatisticsNative(
    long HeapUsedBytes,
    long HeapCommittedBytes,
    long HeapMaxBytes,
    long YoungGcCount,
    long YoungGcTimeMs,
    long FullGcCount,
    long FullGcTimeMs,
    long ThreadCount,
    long PeakThreadCount,
    long ProcessCpuTimeNs,
    long UptimeMs,
    long AllocatedBytes,
    long EdenUsedBytes,
    long SurvivorUsedBytes,
    long OldUsedBytes,
    long DaemonThreadCount,
    long TotalStartedThreadCount,
    long AvailableProcessors);
