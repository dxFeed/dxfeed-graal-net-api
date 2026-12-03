// <copyright file="NetTestExposition.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The input of the exposition and its totals go with the renderer.
#pragma warning disable SA1402

/// <summary>
/// The sums over all connectors of all instances that the exposition prints.
/// </summary>
/// <param name="ReadBytes">The bytes read.</param>
/// <param name="WrittenBytes">The bytes written.</param>
/// <param name="ReadRecords">The data records read.</param>
/// <param name="WrittenRecords">The data records written.</param>
/// <param name="V2">The statistics v2, or null when no connector has them.</param>
public sealed record NetTestConnectorTotals(
    long ReadBytes,
    long WrittenBytes,
    long ReadRecords,
    long WrittenRecords,
    NetTestConnectorTotalsV2? V2)
{
    /// <summary>
    /// Sums the connectors; the statistics v2 have the values of v1 too, and are the later ones.
    /// </summary>
    /// <param name="connectors">The connectors of one snapshot.</param>
    /// <returns>The totals.</returns>
    public static NetTestConnectorTotals Of(IEnumerable<MessageConnectorInfo> connectors)
    {
        long readBytes = 0, writtenBytes = 0, readRecords = 0, writtenRecords = 0;
        long lagUs = 0, rttUs = 0, subRecords = 0;
        var anyV2 = false;
        foreach (var connector in connectors)
        {
            var io = connector.IoStatistics;
            var v1 = connector.Statistics;
            readBytes += io?.ReadBytes ?? v1.ReadBytes;
            writtenBytes += io?.WrittenBytes ?? v1.WrittenBytes;
            readRecords += io?.ReadDataRecords ?? v1.ReadDataRecords;
            writtenRecords += io?.WrittenDataRecords ?? v1.WrittenDataRecords;
            if (io != null)
            {
                anyV2 = true;
                lagUs += io.ReadDataLagSumUs;
                rttUs += io.ReadRttSumUs + io.WrittenRttSumUs;
                subRecords += io.ReadSubRecords + io.WrittenSubRecords;
            }
        }

        return new NetTestConnectorTotals(
            readBytes,
            writtenBytes,
            readRecords,
            writtenRecords,
            anyV2 ? new NetTestConnectorTotalsV2(lagUs, rttUs, subRecords) : null);
    }
}

/// <summary>
/// The sums of the connector statistics v2.
/// </summary>
/// <param name="ReadDataLagSumUs">The sum of the lags of the data records read, in microseconds.</param>
/// <param name="RttSumUs">The sum of the round-trip times of the records read and written, in microseconds.</param>
/// <param name="SubRecords">The subscription records read and written.</param>
public sealed record NetTestConnectorTotalsV2(long ReadDataLagSumUs, long RttSumUs, long SubRecords);

/// <summary>
/// Everything one exposition shows. It is plain data that the statistics thread collects once per interval from the
/// counters it keeps, so that rendering reads no clock and calls nothing in the native library.
/// </summary>
public sealed class NetTestMetricsInput
{
    /// <summary>
    /// Gets the label <c>tool</c>: the <c>implementation</c> of the summary.
    /// </summary>
    public string Tool { get; init; } = "net-api";

    /// <summary>
    /// Gets the side of the tool: the label <c>side</c> and the set of metrics.
    /// </summary>
    public NetTestMode Side { get; init; }

    /// <summary>
    /// Gets the name of the run: the label <c>name</c>.
    /// </summary>
    public string Name { get; init; } = "NetTest";

    /// <summary>
    /// Gets the label <c>spec_version</c> of <c>nettest_info</c>.
    /// </summary>
    public string SpecVersion { get; init; } = NetTestHelp.SpecVersion;

    /// <summary>
    /// Gets the label <c>version</c> of <c>nettest_info</c>: the version of the tool.
    /// </summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>
    /// Gets the label <c>sdk_version</c> of <c>nettest_info</c>; empty when unknown.
    /// </summary>
    public string? SdkVersion { get; init; }

    /// <summary>
    /// Gets the label <c>role</c> of <c>nettest_info</c>, as the summary writes it.
    /// </summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>
    /// Gets the label <c>event</c> of <c>nettest_info</c>.
    /// </summary>
    public string Event { get; init; } = string.Empty;

    /// <summary>
    /// Gets the label <c>collector</c> of <c>nettest_info</c>; empty without a collector.
    /// </summary>
    public string? Collector { get; init; }

    /// <summary>
    /// Gets the cumulative records of each instance, in order: the series <c>nettest_records_total</c>.
    /// </summary>
    public IReadOnlyList<long> InstanceRecords { get; init; } = Array.Empty<long>();

    /// <summary>
    /// Gets the open connections of each instance, in order: the series <c>nettest_connections</c>.
    /// </summary>
    public IReadOnlyList<int> InstanceConnections { get; init; } = Array.Empty<int>();

    /// <summary>
    /// Gets, on <c>c</c>, the e2e lags of the whole run; the caller owns it and does not change it during the render.
    /// </summary>
    public NetTestLagInterval? Lags { get; init; }

    /// <summary>
    /// Gets, on <c>p</c>, the cumulative nanoseconds of the batch fills and publishing calls.
    /// </summary>
    public long PublishNanos { get; init; }

    /// <summary>
    /// Gets, on <c>p</c>, the publishing calls.
    /// </summary>
    public long PublishCalls { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with a schedule, the slip of the last batch in nanoseconds; null without a sample.
    /// </summary>
    public long? ScheduleSlipNanos { get; init; }

    /// <summary>
    /// Gets the connector totals, or null when the snapshot failed: the series are then not printed.
    /// </summary>
    public NetTestConnectorTotals? Connectors { get; init; }

    /// <summary>
    /// Gets the runtime values; an absent value has no sample.
    /// </summary>
    public NetTestRuntimeSample Runtime { get; init; }
}

/// <summary>
/// The text exposition of Prometheus for the metrics of <c>nettest/1</c> ("Metrics"). Names, types and labels are those
/// of the specification and of the kit samples; the numbers use the invariant culture.
/// </summary>
public static class NetTestExposition
{
    /// <summary>
    /// The content type of the exposition.
    /// </summary>
    public const string ContentType = "text/plain; version=0.0.4; charset=utf-8";

    private static readonly long[] BucketBoundsNanos =
    {
        50_000, 100_000, 250_000, 500_000, 1_000_000, 2_500_000, 5_000_000, 10_000_000, 25_000_000, 50_000_000,
        100_000_000, 250_000_000, 1_000_000_000,
    };

    private static readonly string[] BucketLabels =
    {
        "0.00005", "0.0001", "0.00025", "0.0005", "0.001", "0.0025", "0.005", "0.01", "0.025", "0.05", "0.1", "0.25", "1",
        "+Inf",
    };

    /// <summary>
    /// Renders the exposition.
    /// </summary>
    /// <param name="input">The values to show.</param>
    /// <returns>The text, every line ended with <c>\n</c>.</returns>
    public static string Render(NetTestMetricsInput input)
    {
        var producer = input.Side == NetTestMode.Producer;
        var sb = new StringBuilder(4096);
        var common = CommonLabels(input);

        Header(sb, "nettest_info", "The configuration of the NetTest run.", "gauge");
        Sample(sb, "nettest_info", common + InfoLabels(input), "1");

        Header(sb, "nettest_records_total", producer ? "The published events." : "The received events.", "counter");
        for (var i = 0; i < input.InstanceRecords.Count; i++)
        {
            Sample(sb, "nettest_records_total", common + Connection(i), Integer(input.InstanceRecords[i]));
        }

        if (producer)
        {
            Header(sb, "nettest_publish_seconds_total", "The time of the batch fills and the publishing calls.", "counter");
            Sample(sb, "nettest_publish_seconds_total", common, Seconds(input.PublishNanos));
            Header(sb, "nettest_publish_calls_total", "The publishing calls.", "counter");
            Sample(sb, "nettest_publish_calls_total", common, Integer(input.PublishCalls));
            Header(sb, "nettest_schedule_slip_seconds", "The schedule slip of the last batch.", "gauge");
            if (input.ScheduleSlipNanos is { } slip)
            {
                Sample(sb, "nettest_schedule_slip_seconds", common, Seconds(slip));
            }
        }
        else
        {
            Lags(sb, common, input.Lags ?? new NetTestLagInterval());
        }

        Header(sb, "nettest_connections", "The open connections.", "gauge");
        for (var i = 0; i < input.InstanceConnections.Count; i++)
        {
            Sample(sb, "nettest_connections", common + Connection(i), Integer(input.InstanceConnections[i]));
        }

        Connectors(sb, common, input.Connectors, !producer);
        Runtime(sb, common, input.Runtime);
        return sb.ToString();
    }

    private static void Lags(StringBuilder sb, string common, NetTestLagInterval lags)
    {
        Header(sb, "nettest_e2e_lag_seconds", "The receive time minus the time of the event.", "histogram");
        var counts = new long[BucketBoundsNanos.Length];
        lags.Histogram.CumulativeCounts(BucketBoundsNanos, counts);
        for (var i = 0; i < counts.Length; i++)
        {
            Sample(sb, "nettest_e2e_lag_seconds_bucket", common + ",le=\"" + BucketLabels[i] + "\"", Integer(counts[i]));
        }

        var stats = lags.Stats;
        Sample(sb, "nettest_e2e_lag_seconds_bucket", common + ",le=\"+Inf\"", Integer(stats.Count));
        Sample(sb, "nettest_e2e_lag_seconds_sum", common, Seconds(stats.Sum));
        Sample(sb, "nettest_e2e_lag_seconds_count", common, Integer(stats.Count));
        Header(sb, "nettest_e2e_lag_negative_total", "The events received with a negative lag.", "counter");
        Sample(sb, "nettest_e2e_lag_negative_total", common, Integer(stats.Negative));
    }

    private static void Connectors(StringBuilder sb, string common, NetTestConnectorTotals? totals, bool consumer)
    {
        Counter(sb, "nettest_connector_read_bytes_total", "The bytes read by the connectors.", common, totals?.ReadBytes);
        Counter(sb, "nettest_connector_written_bytes_total", "The bytes written by the connectors.", common, totals?.WrittenBytes);
        Counter(sb, "nettest_connector_read_records_total", "The data records read by the connectors.", common, totals?.ReadRecords);
        Counter(sb, "nettest_connector_written_records_total", "The data records written by the connectors.", common, totals?.WrittenRecords);

        // The statistics v2 are absent on older libraries: their metrics are absent altogether.
        if (totals?.V2 is not { } v2)
        {
            return;
        }

        if (consumer)
        {
            Header(sb, "nettest_connector_lag_seconds_total", "The sum of the connector lags of the data records read.", "counter");
            Sample(sb, "nettest_connector_lag_seconds_total", common, Micros(v2.ReadDataLagSumUs));
        }

        Header(sb, "nettest_connector_rtt_seconds_total", "The sum of the round-trip times of the records read and written by the connectors.", "counter");
        Sample(sb, "nettest_connector_rtt_seconds_total", common, Micros(v2.RttSumUs));
        Header(sb, "nettest_connector_sub_records_total", "The subscription records read and written by the connectors.", "counter");
        Sample(sb, "nettest_connector_sub_records_total", common, Integer(v2.SubRecords));
    }

    private static void Runtime(StringBuilder sb, string common, NetTestRuntimeSample runtime)
    {
        Header(sb, "nettest_runtime_heap_used_bytes", "The used heap.", "gauge");
        Optional(sb, "nettest_runtime_heap_used_bytes", common, runtime.HeapUsedBytes, Integer);
        Header(sb, "nettest_runtime_heap_committed_bytes", "The committed heap.", "gauge");
        Optional(sb, "nettest_runtime_heap_committed_bytes", common, runtime.HeapCommittedBytes, Integer);
        Header(sb, "nettest_runtime_gc_total", "The collections.", "counter");
        Optional(sb, "nettest_runtime_gc_total", common, runtime.GcCount, Integer);
        Header(sb, "nettest_runtime_gc_seconds_total", "The time of the collections.", "counter");
        Optional(sb, "nettest_runtime_gc_seconds_total", common, runtime.GcTimeMs, Millis);
        Header(sb, "nettest_runtime_cpu_seconds_total", "The CPU time of the process.", "counter");
        Optional(sb, "nettest_runtime_cpu_seconds_total", common, runtime.CpuNs, Seconds);
    }

    private static void Counter(StringBuilder sb, string name, string help, string common, long? value)
    {
        Header(sb, name, help, "counter");
        if (value is { } v)
        {
            Sample(sb, name, common, Integer(v));
        }
    }

    private static void Optional(StringBuilder sb, string name, string common, long? value, Func<long, string> format)
    {
        if (value is { } v)
        {
            Sample(sb, name, common, format(v));
        }
    }

    private static void Header(StringBuilder sb, string name, string help, string type) =>
        sb.Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n')
            .Append("# TYPE ").Append(name).Append(' ').Append(type).Append('\n');

    private static void Sample(StringBuilder sb, string name, string labels, string value) =>
        sb.Append(name).Append('{').Append(labels).Append("} ").Append(value).Append('\n');

    private static string CommonLabels(NetTestMetricsInput input) =>
        $"tool=\"{Escape(input.Tool)}\",side=\"{(input.Side == NetTestMode.Producer ? "producer" : "consumer")}\",name=\"{Escape(input.Name)}\"";

    private static string InfoLabels(NetTestMetricsInput input) =>
        $",spec_version=\"{Escape(input.SpecVersion)}\",version=\"{Escape(input.Version)}\"," +
        $"sdk_version=\"{Escape(input.SdkVersion ?? string.Empty)}\",role=\"{Escape(input.Role)}\"," +
        $"event=\"{Escape(input.Event)}\",collector=\"{Escape(input.Collector ?? string.Empty)}\"";

    private static string Connection(int index) =>
        ",connection=\"" + (index + 1).ToString(CultureInfo.InvariantCulture) + "\"";

    private static string Integer(long value) =>
        value.ToString(CultureInfo.InvariantCulture);

    private static string Seconds(long nanos) =>
        Decimal(nanos, 1_000_000_000m);

    private static string Millis(long millis) =>
        Decimal(millis, 1000m);

    private static string Micros(long micros) =>
        Decimal(micros, 1_000_000m);

    // Exact decimal text, with no exponent: a parser needs no special case for it.
    private static string Decimal(long value, decimal divisor) =>
        (value / divisor).ToString(CultureInfo.InvariantCulture);

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
}
