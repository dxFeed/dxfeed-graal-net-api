// <copyright file="NetTestLines.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The samples are small records that only this formatter takes.
#pragma warning disable SA1402

/// <summary>
/// The values of one instance for one statistics interval.
/// </summary>
/// <param name="Records">The events published or received in the interval.</param>
/// <param name="Nanos">
/// On a producer the sum of the batch times weighted by their events (<c>sum(batch_records * batch_ns)</c>), on a
/// consumer the sum of the e2e lags in nanoseconds, negative ones with their sign.
/// </param>
public readonly record struct NetTestInstanceSample(long Records, long Nanos);

/// <summary>
/// A sample of the runtime counters; a value the runtime does not give is null.
/// </summary>
/// <param name="HeapUsedBytes">The used heap in bytes.</param>
/// <param name="HeapCommittedBytes">The committed heap in bytes.</param>
/// <param name="GcCount">The cumulative number of collections.</param>
/// <param name="GcTimeMs">The cumulative collection time in milliseconds.</param>
/// <param name="CpuNs">The cumulative CPU time of the process in nanoseconds.</param>
public readonly record struct NetTestRuntimeSample(
    long? HeapUsedBytes,
    long? HeapCommittedBytes,
    long? GcCount,
    long? GcTimeMs,
    long? CpuNs);

/// <summary>
/// The output lines of NetTest (<c>nettest/1</c>, "Output lines"): the statistics block, the runtime line and the
/// metrics line, byte for byte as the specification writes them. The formatter reads neither the clock nor the
/// culture, and prints nothing.
/// </summary>
public static class NetTestLines
{
    private const long BytesPerMebibyte = 1024 * 1024;

    /// <summary>
    /// Formats an integer in the invariant culture with its thousands grouped by <c>,</c> (<c>1,000,012</c>,
    /// <c>-1,234</c>), as Java's <c>NumberFormat.getIntegerInstance(Locale.US)</c> prints it.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Group(long value)
    {
        // The text of the value itself, so that long.MinValue needs no negation.
        var digits = value.ToString(CultureInfo.InvariantCulture);
        var start = value < 0 ? 1 : 0;
        var sb = new StringBuilder(digits.Length + (digits.Length / 3));
        sb.Append(digits, 0, start);
        var length = digits.Length - start;
        for (var i = 0; i < length; i++)
        {
            if (i > 0 && (length - i) % 3 == 0)
            {
                sb.Append(',');
            }

            sb.Append(digits[start + i]);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Formats the statistics block of an interval: the summary line and a line per instance.
    /// </summary>
    /// <param name="side">The side: the producer or the consumer.</param>
    /// <param name="name">The name of the run.</param>
    /// <param name="intervalNs">The real length of the interval in nanoseconds.</param>
    /// <param name="connections">The open connections of the connectors of all instances.</param>
    /// <param name="instances">The values of each instance, in the order of the instances.</param>
    /// <returns>The lines without line breaks.</returns>
    public static IReadOnlyList<string> StatisticsLines(
        NetTestMode side,
        string name,
        long intervalNs,
        int connections,
        IReadOnlyList<NetTestInstanceSample> instances)
    {
        Int128 records = 0;
        Int128 nanos = 0;
        foreach (var instance in instances)
        {
            records += instance.Records;
            nanos += instance.Nanos;
        }

        var tag = side == NetTestMode.Producer ? "NetTestProducerSide" : "NetTestConsumerSide";
        var lines = new List<string>(instances.Count + 1)
        {
            $"{{*{tag}-{name}*}} data {Group(Rate(records, intervalNs))} rps, lag {Group(Lag(nanos, records))} us, " +
            $"instances {instances.Count.ToString(CultureInfo.InvariantCulture)}, " +
            $"connections {connections.ToString(CultureInfo.InvariantCulture)}",
        };

        for (var i = 0; i < instances.Count; i++)
        {
            var instance = instances[i];
            lines.Add(
                $"    {name}.{(i + 1).ToString(CultureInfo.InvariantCulture)} " +
                $"data {Group(Rate(instance.Records, intervalNs))} rps, " +
                $"lag {Group(Lag(instance.Nanos, instance.Records))} us");
        }

        return lines;
    }

    /// <summary>
    /// Formats the runtime line that follows each statistics block.
    /// </summary>
    /// <param name="name">The name of the run.</param>
    /// <param name="intervalNs">The real length of the interval in nanoseconds.</param>
    /// <param name="previous">The sample at the start of the interval.</param>
    /// <param name="current">The sample at the end of the interval.</param>
    /// <returns>The line without a line break.</returns>
    public static string RuntimeLine(
        string name,
        long intervalNs,
        in NetTestRuntimeSample previous,
        in NetTestRuntimeSample current)
    {
        // A cumulative counter that is absent in either sample, or went back, is n/a.
        var gcCount = Growth(previous.GcCount, current.GcCount);
        var gcTime = Growth(previous.GcTimeMs, current.GcTimeMs);
        var cpu = Growth(previous.CpuNs, current.CpuNs);
        var gc = gcCount is { } count && gcTime is { } time
            ? $"{Group(count)} ({Group(time)} ms)"
            : "n/a";
        var cpuPercent = cpu is { } cpuNs && intervalNs > 0
            ? Group(Clamp((Int128)cpuNs * 100 / intervalNs)) + "%"
            : "n/a";
        return $"{{*NetTestRuntime-{name}*}} heap {Megabytes(current.HeapUsedBytes)} of " +
               $"{Megabytes(current.HeapCommittedBytes)}, gc {gc}, cpu {cpuPercent}";
    }

    /// <summary>
    /// Formats the metrics line, printed once at the start when the metrics server is bound.
    /// </summary>
    /// <param name="name">The name of the run.</param>
    /// <param name="host">The host of the server.</param>
    /// <param name="port">The bound port.</param>
    /// <returns>The line without a line break.</returns>
    public static string MetricsLine(string name, string host, int port) =>
        $"{{*NetTestMetrics-{name}*}} http://{host}:{port.ToString(CultureInfo.InvariantCulture)}/metrics";

    /// <summary>
    /// Joins lines into one string with a line break after each, so that a statistics block and its runtime line
    /// reach the output in one write and no other output comes between them.
    /// </summary>
    /// <param name="lines">The lines without line breaks.</param>
    /// <param name="lineBreak">The line break of the platform.</param>
    /// <returns>The text.</returns>
    public static string ToSingleWrite(IEnumerable<string> lines, string lineBreak)
    {
        var sb = new StringBuilder();
        foreach (var line in lines)
        {
            sb.Append(line).Append(lineBreak);
        }

        return sb.ToString();
    }

    /// <summary>
    /// The events of the interval per second of its real length, <c>records * 1e9 / interval_ns</c> with integer
    /// division; 0 for an empty interval.
    /// </summary>
    private static long Rate(Int128 records, long intervalNs) =>
        records <= 0 || intervalNs <= 0 ? 0 : Clamp(records * 1_000_000_000 / intervalNs);

    /// <summary>
    /// The lag in microseconds, <c>nanos / records / 1000</c>, each division toward zero; 0 without records.
    /// </summary>
    private static long Lag(Int128 nanos, Int128 records) =>
        records <= 0 ? 0 : Clamp(nanos / records / 1000);

    private static long Clamp(Int128 value) =>
        value > long.MaxValue ? long.MaxValue : value < long.MinValue ? long.MinValue : (long)value;

    private static long? Growth(long? previous, long? current) =>
        previous is { } p && current is { } c && c >= p ? c - p : null;

    private static string Megabytes(long? bytes) =>
        bytes is { } value ? Group(value / BytesPerMebibyte) + " MB" : "n/a";
}
