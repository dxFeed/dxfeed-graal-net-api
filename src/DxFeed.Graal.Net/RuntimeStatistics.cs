// <copyright file="RuntimeStatistics.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net;

/// <summary>
/// The runtime statistics of the Graal isolate that runs the API, and of its process:
/// the heap, the garbage collection, the threads, the CPU time of the process and the uptime.
/// <para>
/// A value is <c>-1</c> when the platform or the garbage collector does not give it, otherwise it is <c>0</c> or more.
/// The heap pool and garbage collection values follow the Serial GC, the GC of the default native package:
/// a package built with another GC (G1) has no such pools and collectors, and these values are <c>-1</c> there.
/// </para>
/// <para>
/// Each value is read on its own, so the statistics are not one atomic snapshot: a heap value and a GC count may come
/// from moments around one collection. The counts and times are cumulative since the isolate started: the difference
/// of two snapshots gives the activity between them. The CPU time and the processors are those of the whole process.
/// </para>
/// </summary>
public sealed class RuntimeStatistics
{
    private const string SinceVersion = "3.17.0";

    private RuntimeStatistics(RuntimeStatisticsNative native)
    {
        HeapUsedBytes = native.HeapUsedBytes;
        HeapCommittedBytes = native.HeapCommittedBytes;
        HeapMaxBytes = native.HeapMaxBytes;
        YoungGcCount = native.YoungGcCount;
        YoungGcTimeMs = native.YoungGcTimeMs;
        FullGcCount = native.FullGcCount;
        FullGcTimeMs = native.FullGcTimeMs;
        ThreadCount = native.ThreadCount;
        PeakThreadCount = native.PeakThreadCount;
        ProcessCpuTimeNs = native.ProcessCpuTimeNs;
        UptimeMs = native.UptimeMs;
        AllocatedBytes = native.AllocatedBytes;
        EdenUsedBytes = native.EdenUsedBytes;
        SurvivorUsedBytes = native.SurvivorUsedBytes;
        OldUsedBytes = native.OldUsedBytes;
        DaemonThreadCount = native.DaemonThreadCount;
        TotalStartedThreadCount = native.TotalStartedThreadCount;
        AvailableProcessors = native.AvailableProcessors;
    }

    /// <summary>
    /// Gets the bytes of the heap of the isolate in use, garbage not yet collected included.
    /// </summary>
    public long HeapUsedBytes { get; }

    /// <summary>
    /// Gets the bytes of the heap of the isolate taken from the system, <see cref="HeapUsedBytes"/> or more.
    /// </summary>
    public long HeapCommittedBytes { get; }

    /// <summary>
    /// Gets the bytes the heap of the isolate may grow to (<c>-Xmx</c>, by default a part of the physical memory).
    /// </summary>
    public long HeapMaxBytes { get; }

    /// <summary>
    /// Gets the incremental (young generation) collections of the isolate since it started;
    /// <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long YoungGcCount { get; }

    /// <summary>
    /// Gets the total time of the incremental collections, in milliseconds;
    /// <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long YoungGcTimeMs { get; }

    /// <summary>
    /// Gets the collections of the whole heap of the isolate since it started;
    /// <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long FullGcCount { get; }

    /// <summary>
    /// Gets the total time of the collections of the whole heap, in milliseconds;
    /// <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long FullGcTimeMs { get; }

    /// <summary>
    /// Gets the live Java threads of the isolate: its own threads and the attached native threads.
    /// </summary>
    public long ThreadCount { get; }

    /// <summary>
    /// Gets the peak of <see cref="ThreadCount"/> since the isolate started.
    /// </summary>
    public long PeakThreadCount { get; }

    /// <summary>
    /// Gets the CPU time of the whole process, user plus system, in nanoseconds:
    /// every isolate of the process reports the same value. The step is the one of the system (on Windows 15.625 ms).
    /// </summary>
    public long ProcessCpuTimeNs { get; }

    /// <summary>
    /// Gets the time since the isolate started, in milliseconds.
    /// </summary>
    public long UptimeMs { get; }

    /// <summary>
    /// Gets the bytes allocated by all threads of the isolate since it started;
    /// <c>-1</c> when the runtime does not give it (GraalVM 25.5).
    /// </summary>
    public long AllocatedBytes { get; }

    /// <summary>
    /// Gets the bytes in use in the eden space of the young generation; <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long EdenUsedBytes { get; }

    /// <summary>
    /// Gets the bytes in use in the survivor space of the young generation;
    /// <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long SurvivorUsedBytes { get; }

    /// <summary>
    /// Gets the bytes in use in the old generation: its growth across collections shows objects that stay alive;
    /// <c>-1</c> when the GC does not give it (G1).
    /// </summary>
    public long OldUsedBytes { get; }

    /// <summary>
    /// Gets the live daemon threads of the isolate; the attached native threads count as daemon threads.
    /// </summary>
    public long DaemonThreadCount { get; }

    /// <summary>
    /// Gets the Java threads started or attached in the isolate since it started.
    /// </summary>
    public long TotalStartedThreadCount { get; }

    /// <summary>
    /// Gets the processors available to the process, container limits considered:
    /// divide a CPU load by it to get the load per core.
    /// </summary>
    public long AvailableProcessors { get; }

    /// <summary>
    /// Gets the runtime statistics of the isolate and its process.
    /// <para>
    /// The call creates the isolate if the API has not created it yet, needs no endpoint, and works after
    /// the endpoints are closed. The first call may take some milliseconds; the next ones are cheap.
    /// </para>
    /// </summary>
    /// <returns>The statistics.</returns>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.17.0.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the statistics could not be read.</exception>
    public static RuntimeStatistics Get() =>
        Get(FeatureNative.Default);

    /// <summary>
    /// Returns a string representation of the statistics, all values on one line.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "RuntimeStatistics{" +
        "heapUsedBytes = " + HeapUsedBytes +
        ", heapCommittedBytes = " + HeapCommittedBytes +
        ", heapMaxBytes = " + HeapMaxBytes +
        ", youngGcCount = " + YoungGcCount +
        ", youngGcTimeMs = " + YoungGcTimeMs +
        ", fullGcCount = " + FullGcCount +
        ", fullGcTimeMs = " + FullGcTimeMs +
        ", threadCount = " + ThreadCount +
        ", peakThreadCount = " + PeakThreadCount +
        ", processCpuTimeNs = " + ProcessCpuTimeNs +
        ", uptimeMs = " + UptimeMs +
        ", allocatedBytes = " + AllocatedBytes +
        ", edenUsedBytes = " + EdenUsedBytes +
        ", survivorUsedBytes = " + SurvivorUsedBytes +
        ", oldUsedBytes = " + OldUsedBytes +
        ", daemonThreadCount = " + DaemonThreadCount +
        ", totalStartedThreadCount = " + TotalStartedThreadCount +
        ", availableProcessors = " + AvailableProcessors +
        "}";

    /// <summary>
    /// Gets the runtime statistics after checking the feature with the given feature check.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns>The statistics.</returns>
    internal static RuntimeStatistics Get(FeatureNative features)
    {
        features.Require(FeatureNative.RuntimeStatistics, SinceVersion);
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.GetRuntimeStatistics(thread, out var native));
        return FromNative(native);
    }

    /// <summary>
    /// Creates the statistics from the native struct.
    /// </summary>
    /// <param name="native">The struct filled by the native library.</param>
    /// <returns>The statistics with the same values.</returns>
    internal static RuntimeStatistics FromNative(RuntimeStatisticsNative native) =>
        new(native);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_get_runtime_statistics")]
        public static extern int GetRuntimeStatistics(nint thread, out RuntimeStatisticsNative stats);
    }
}
