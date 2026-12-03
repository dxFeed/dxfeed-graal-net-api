// <copyright file="NetTestSummary.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.ErrorHandling;
using static DxFeed.Graal.Net.Tools.NetTest.NetTestUnits;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The tool description is read for the summary only.
#pragma warning disable SA1402

/// <summary>
/// What the summary says about the tool and the library under it. A value that the library cannot give is null.
/// </summary>
/// <param name="SdkVersion">The version of the native SDK.</param>
/// <param name="QdVersion">The QDS version.</param>
/// <param name="Vendor">The vendor and version of the runtime.</param>
/// <param name="March">The target machine of the native build.</param>
/// <param name="Gc">The names of the garbage collectors.</param>
public sealed record NetTestToolInfo(string? SdkVersion, string? QdVersion, string? Vendor, string? March, string? Gc)
{
    /// <summary>
    /// Reads the values from the library; a call that fails (an SDK that is too old) leaves its values null.
    /// </summary>
    /// <returns>The description.</returns>
    public static NetTestToolInfo Read()
    {
        string? sdk = null;
        BuildInfo? build = null;
        try
        {
            sdk = DxFeed.Graal.Net.SdkVersion.Get();
        }
        catch (Exception e) when (e is NotSupportedException or GraalException or InvalidOperationException)
        {
            // Left null: the summary says so.
        }

        try
        {
            build = BuildInfo.Get();
        }
        catch (Exception e) when (e is NotSupportedException or GraalException or InvalidOperationException)
        {
            // Left null: the summary says so.
        }

        return new NetTestToolInfo(sdk, build?.QdVersion, build?.Vendor, build?.March, build?.Gc);
    }
}

/// <summary>
/// The summary file of a run (schema <c>nettest-summary/1</c>) and the way it is written.
/// </summary>
public static class NetTestSummary
{
    private const long BytesPerMebibyte = 1024 * 1024;

    /// <summary>
    /// Gets the text of the summary of a run.
    /// </summary>
    /// <param name="settings">The settings of the run.</param>
    /// <param name="info">What is known about the tool and the library.</param>
    /// <param name="result">The result of the run.</param>
    /// <returns>The JSON text as UTF-8.</returns>
    public static byte[] Format(NetTestSettings settings, NetTestToolInfo info, NetTestRunResult result)
    {
        var report = result.Report;
        var producer = settings.Mode == NetTestMode.Producer;

        // The credentials of the address and of the properties are masked wherever they would appear.
        var secrets = NetTestSecrets.Of(settings);
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("schema", "nettest-summary/1");
            w.WriteString("spec_version", NetTestHelp.SpecVersion);
            WriteTool(w, info);
            w.WriteString("side", producer ? "producer" : "consumer");
            w.WriteString("name", settings.Name);
            w.WriteStartArray("args");
            foreach (var argument in settings.Arguments)
            {
                w.WriteStringValue(secrets.Mask(argument));
            }

            w.WriteEndArray();
            WriteConfig(w, settings, secrets);
            w.WriteNumber("start_epoch_ns", report.StartEpochNanos);
            w.WriteNumber("end_epoch_ns", report.EndEpochNanos);
            w.WriteString("status", result.Status.Name());
            w.WriteNumber("exit_code", result.Status.ExitCode());
            WriteString(w, "error", string.IsNullOrEmpty(result.Error) ? null : secrets.Mask(result.Error!));

            long records = 0;
            foreach (var interval in report.Intervals)
            {
                records += interval.Records;
            }

            w.WriteNumber("records", records);
            w.WriteNumber("rate", RatePerSecond(records, report.EndEpochNanos - report.StartEpochNanos));
            w.WriteString("time_source", "actual");
            w.WriteString("time_resolution", settings.IsNanoTimeOn ? "ns" : "ms");
            WriteIntervals(w, report.Intervals);
            WriteE2e(w, report.E2e);
            WritePublish(w, report.Publish);
            WriteSlip(w, report);
            WriteNumber(w, "symbols_seen", report.SymbolsSeen);
            WriteRuntime(w, report);
            WriteConnectors(w, report.Connectors, secrets);
            w.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Writes the summary through <c>&lt;file&gt;.tmp</c> and a rename, so that a reader never sees half of it.
    /// </summary>
    /// <param name="file">The summary file.</param>
    /// <param name="content">The content.</param>
    /// <returns>Null when the file was written; otherwise the reason, the text after the file name in the error.</returns>
    public static string? Write(string file, byte[] content)
    {
        var temporary = file + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            File.Move(temporary, file, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                      or NotSupportedException)
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                // The original failure is the one to report.
            }

            return e.Message;
        }
    }

    /// <summary>
    /// Gets the growth of a cumulative runtime counter; null when either value is absent or the counter went back.
    /// </summary>
    private static long? Growth(long? from, long? to) =>
        from is { } f && to is { } t && f >= 0 && t >= f ? t - f : null;

    internal static string ToolVersion()
    {
        var version = typeof(NetTestSummary).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        if (string.IsNullOrEmpty(version))
        {
            return "0.0.0";
        }

        // The source revision after the plus sign is not part of the version.
        var plus = version.IndexOf('+');
        return plus < 0 ? version : version.Substring(0, plus);
    }

    private static void WriteString(Utf8JsonWriter w, string name, string? value)
    {
        if (value == null)
        {
            w.WriteNull(name);
        }
        else
        {
            w.WriteString(name, value);
        }
    }

    private static void WriteNumber(Utf8JsonWriter w, string name, long? value)
    {
        if (value is { } number)
        {
            w.WriteNumber(name, number);
        }
        else
        {
            w.WriteNull(name);
        }
    }

    private static void WriteTool(Utf8JsonWriter w, NetTestToolInfo info)
    {
        w.WriteStartObject("tool");
        w.WriteString("implementation", "net-api");
        w.WriteString("name", NetTestParser.ToolName);
        w.WriteString("version", ToolVersion());
        WriteString(w, "sdk_version", info.SdkVersion);
        WriteString(w, "qd_version", info.QdVersion);
        w.WriteStartObject("build");
        WriteString(w, "vendor", info.Vendor);
        WriteString(w, "march", info.March);
        WriteString(w, "gc", info.Gc);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    private static void WriteConfig(Utf8JsonWriter w, NetTestSettings s, NetTestSecrets secrets)
    {
        var producer = s.Mode == NetTestMode.Producer;
        w.WriteStartObject("config");
        w.WriteString("address", secrets.MaskAddress(s.Address));
        w.WriteNumber("symbols", s.Symbols);
        w.WriteString("symbols_source", s.SymbolsFile != null ? "file" : "generated");
        w.WriteNumber("instances", s.Instances);
        WriteNumber(w, "rate_limit", producer ? s.RateLimit : null);
        WriteNumber(w, "batch", producer ? s.Batch : null);
        w.WriteString("event", s.Event.ToString());
        WriteString(w, "collector", s.Collector?.ToString().ToLowerInvariant());
        w.WriteString("role", RoleName(s.Role));
        if (producer)
        {
            w.WriteBoolean("reuse", s.Reuse);

            // .NET maps the events to native memory on every call, so a reused batch is not reused below it.
            w.WriteBoolean("reuse_effective", false);
        }
        else
        {
            w.WriteNull("reuse");
            w.WriteNull("reuse_effective");
        }

        w.WriteBoolean("conflated", s.Conflated);
        w.WriteNumber("period_ms", s.PeriodMs);
        WriteNumber(w, "warmup_ms", s.WarmupMs);
        WriteNumber(w, "duration_ms", s.DurationMs);
        w.WriteBoolean("nano_time", s.IsNanoTimeOn);
        w.WriteStartArray("isolate_arguments");
        foreach (var argument in s.IsolateArguments)
        {
            w.WriteStringValue(secrets.Mask(argument));
        }

        w.WriteEndArray();
        WriteString(w, "delivery", producer ? null : s.Delivery.ToString().ToLowerInvariant());
        w.WriteEndObject();
    }

    internal static string RoleName(NetTestRole role) =>
        role switch
        {
            NetTestRole.Publisher => "PUBLISHER",
            NetTestRole.StreamPublisher => "STREAM_PUBLISHER",
            NetTestRole.Feed => "FEED",
            _ => "STREAM_FEED",
        };

    private static void WriteIntervals(Utf8JsonWriter w, IReadOnlyList<NetTestIntervalRecord> intervals)
    {
        w.WriteStartArray("intervals");
        foreach (var i in intervals)
        {
            w.WriteStartObject();
            w.WriteNumber("start_epoch_ms", i.StartEpochNanos / NanosPerMilli);
            w.WriteNumber("end_epoch_ms", i.EndEpochNanos / NanosPerMilli);
            w.WriteString("phase", i.Warmup ? "warmup" : "measure");
            w.WriteNumber("records", i.Records);
            w.WriteNumber("rate", i.Rate);
            WriteNumber(w, "lag_mean_ns", i.LagMeanNs);
            WriteNumber(w, "lag_p50_ns", i.LagP50Ns);
            WriteNumber(w, "lag_p99_ns", i.LagP99Ns);
            WriteNumber(w, "lag_max_ns", i.LagMaxNs);
            WriteNumber(w, "publish_ns_per_event", i.PublishNsPerEvent);
            WriteNumber(w, "slip_max_ns", i.SlipMaxNs);
            WriteNumber(w, "slip_end_ns", i.SlipEndNs);
            w.WriteNumber("connections", i.Connections);
            w.WriteEndObject();
        }

        w.WriteEndArray();
    }

    private static void WriteE2e(Utf8JsonWriter w, NetTestLagInterval? lag)
    {
        if (lag == null)
        {
            w.WriteNull("e2e_lag");
            return;
        }

        var stats = lag.Stats;
        var any = stats.Count > 0;
        w.WriteStartObject("e2e_lag");
        w.WriteNumber("count", stats.Count);
        w.WriteNumber("negative", stats.Negative);
        WriteNumber(w, "p50_ns", any ? lag.Histogram.ValueAtPercentile(50.0) : null);
        WriteNumber(w, "p90_ns", any ? lag.Histogram.ValueAtPercentile(90.0) : null);
        WriteNumber(w, "p99_ns", any ? lag.Histogram.ValueAtPercentile(99.0) : null);
        WriteNumber(w, "p999_ns", any ? lag.Histogram.ValueAtPercentile(99.9) : null);
        WriteNumber(w, "p9999_ns", any ? lag.Histogram.ValueAtPercentile(99.99) : null);
        WriteNumber(w, "max_ns", any ? stats.Max : null);

        // The sum of the signed lags over their count, divided toward zero.
        WriteNumber(w, "mean_ns", any ? stats.Sum / stats.Count : null);
        w.WriteStartObject("histogram");
        w.WriteNumber("lowest", NetTestHistogram.Lowest);
        w.WriteNumber("highest", NetTestHistogram.Highest);
        w.WriteNumber("digits", NetTestHistogram.Digits);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    private static void WritePublish(Utf8JsonWriter w, NetTestPublishSummary? publish)
    {
        if (publish is not { } p)
        {
            w.WriteNull("publish_call");
            return;
        }

        w.WriteStartObject("publish_call");
        w.WriteNumber("calls", p.Calls);
        w.WriteNumber("events", p.Events);
        w.WriteNumber("ns_total", p.Nanos);
        WriteNumber(w, "ns_per_event_mean", p.Events > 0 ? p.Nanos / p.Events : null);
        w.WriteEndObject();
    }

    /// <summary>
    /// The slip of the schedule: the largest of the measured intervals (of all when none is measured), the slip of the
    /// last batch and the growth per second between the ends of the first and the last measured interval.
    /// </summary>
    private static void WriteSlip(Utf8JsonWriter w, NetTestRunReport report)
    {
        if (report.SlipLastNanos is not { } last)
        {
            w.WriteNull("schedule_slip");
            return;
        }

        var measured = new List<NetTestIntervalRecord>();
        foreach (var interval in report.Intervals)
        {
            if (!interval.Warmup)
            {
                measured.Add(interval);
            }
        }

        long max = 0;
        foreach (var interval in report.Intervals)
        {
            if ((measured.Count == 0 || !interval.Warmup) && interval.SlipMaxNs is { } slip)
            {
                max = Math.Max(max, slip);
            }
        }

        long? growth = null;
        if (measured.Count >= 2)
        {
            var first = measured[0];
            var lastInterval = measured[measured.Count - 1];
            var millis = (lastInterval.EndEpochNanos / NanosPerMilli) - (first.EndEpochNanos / NanosPerMilli);
            if (first.SlipEndNs is { } firstSlip && lastInterval.SlipEndNs is { } lastSlip && millis > 0)
            {
                growth = (lastSlip - firstSlip) * 1000 / millis;
            }
        }

        w.WriteStartObject("schedule_slip");
        w.WriteNumber("max_ns", max);
        w.WriteNumber("end_ns", last);
        WriteNumber(w, "growth_ns_per_s", growth);
        w.WriteEndObject();
    }

    /// <summary>
    /// The runtime of the run: the heap of the last sample, the growth of the collections and of the CPU time between
    /// the first and the last sample. A value that the isolate did not give, or that went back, is null.
    /// </summary>
    private static void WriteRuntime(Utf8JsonWriter w, NetTestRunReport report)
    {
        long? heapUsed = null, heapCommitted = null, gcCount = null, gcTime = null, cpuPercent = null, cpuNs = null;
        if (report.FirstRuntime is { } first && report.LastRuntime is { } last)
        {
            heapUsed = last.Sample.HeapUsedBytes is >= 0 and var used ? used / BytesPerMebibyte : null;
            heapCommitted = last.Sample.HeapCommittedBytes is >= 0 and var committed ? committed / BytesPerMebibyte : null;
            gcCount = Growth(first.Sample.GcCount, last.Sample.GcCount);
            gcTime = Growth(first.Sample.GcTimeMs, last.Sample.GcTimeMs);
            cpuNs = Growth(first.Sample.CpuNs, last.Sample.CpuNs);
            var span = last.EpochNanos - first.EpochNanos;
            cpuPercent = cpuNs is { } cpu && span > 0 ? (long)((Int128)cpu * 100 / span) : null;
        }

        w.WriteStartObject("runtime");
        WriteNumber(w, "heap_used_mb", heapUsed);
        WriteNumber(w, "heap_committed_mb", heapCommitted);
        WriteNumber(w, "gc_count", gcCount);
        WriteNumber(w, "gc_time_ms", gcTime);
        WriteNumber(w, "cpu_percent_mean", cpuPercent);
        WriteNumber(w, "cpu_ns", cpuNs);
        w.WriteEndObject();
    }

    private static void WriteConnectors(
        Utf8JsonWriter w,
        IReadOnlyList<MessageConnectorInfo> connectors,
        NetTestSecrets secrets)
    {
        w.WriteStartArray("connectors");
        foreach (var connector in connectors)
        {
            var io = connector.IoStatistics;
            var v1 = connector.Statistics;
            w.WriteStartObject();
            w.WriteString("address", secrets.MaskAddress(connector.Address));
            w.WriteStartObject("v1");

            // The statistics v2 have the values of v1 too; they are the later ones.
            w.WriteNumber("read_bytes", io?.ReadBytes ?? v1.ReadBytes);
            w.WriteNumber("written_bytes", io?.WrittenBytes ?? v1.WrittenBytes);
            w.WriteNumber("read_data_records", io?.ReadDataRecords ?? v1.ReadDataRecords);
            w.WriteNumber("written_data_records", io?.WrittenDataRecords ?? v1.WrittenDataRecords);
            w.WriteNumber("active_connections", io?.ActiveConnectionCount ?? v1.ActiveConnectionCount);
            w.WriteNumber("closed_connections", io?.ClosedConnectionCount ?? v1.ClosedConnectionCount);
            w.WriteEndObject();
            if (io == null)
            {
                w.WriteNull("v2");
            }
            else
            {
                w.WriteStartObject("v2");
                w.WriteNumber("read_sub_records", io.ReadSubRecords);
                w.WriteNumber("written_sub_records", io.WrittenSubRecords);
                w.WriteNumber("data_read_lag_us", io.ReadDataLagSumUs);
                w.WriteNumber("data_write_lag_us", io.WrittenDataLagSumUs);
                w.WriteNumber("read_rtt_us", io.ReadRttSumUs);
                w.WriteNumber("write_rtt_us", io.WrittenRttSumUs);
                w.WriteEndObject();
            }

            w.WriteEndObject();
        }

        w.WriteEndArray();
    }
}
