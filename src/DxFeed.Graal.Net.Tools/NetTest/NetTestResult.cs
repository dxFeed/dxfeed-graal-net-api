// <copyright file="NetTestResult.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The status, the result and the report are one value that the run hands over.
#pragma warning disable SA1402

/// <summary>
/// How a run ended: the <c>status</c> of the summary file and, through it, the exit code.
/// </summary>
public enum NetTestStatus
{
    /// <summary>
    /// The duration ended the run.
    /// </summary>
    Ok,

    /// <summary>
    /// A signal ended the run.
    /// </summary>
    StoppedBySignal,

    /// <summary>
    /// A failure at run time: an endpoint, a publishing call, the symbols.
    /// </summary>
    Error,

    /// <summary>
    /// The watchdog of the consumer found open connections without records.
    /// </summary>
    NoData,

    /// <summary>
    /// The first events of the consumer all lack the nanosecond part.
    /// </summary>
    NanoMissing,
}

/// <summary>
/// The names and exit codes of the statuses.
/// </summary>
public static class NetTestStatusExtensions
{
    /// <summary>
    /// Gets the name of the status in the summary file.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>The name.</returns>
    public static string Name(this NetTestStatus status) =>
        status switch
        {
            NetTestStatus.Ok => "ok",
            NetTestStatus.StoppedBySignal => "stopped_by_signal",
            NetTestStatus.NoData => "no_data",
            NetTestStatus.NanoMissing => "nano_missing",
            _ => "error",
        };

    /// <summary>
    /// Gets the exit code of the status: 0 for a run that ended as planned, 1 for a failure.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>The exit code.</returns>
    public static int ExitCode(this NetTestStatus status) =>
        status is NetTestStatus.Ok or NetTestStatus.StoppedBySignal ? 0 : 1;
}

/// <summary>
/// The publishing totals of a producer run.
/// </summary>
/// <param name="Calls">The publishing calls.</param>
/// <param name="Events">The events published.</param>
/// <param name="Nanos">The nanoseconds of the fills and calls.</param>
public readonly record struct NetTestPublishSummary(long Calls, long Events, long Nanos);

/// <summary>
/// What a run reports besides its status: the times, the intervals and the totals of the summary file.
/// </summary>
public sealed class NetTestRunReport
{
    /// <summary>
    /// Gets the start of the run in nanoseconds since the epoch.
    /// </summary>
    public long StartEpochNanos { get; init; }

    /// <summary>
    /// Gets the end of the run in nanoseconds since the epoch.
    /// </summary>
    public long EndEpochNanos { get; init; }

    /// <summary>
    /// Gets the intervals of the run.
    /// </summary>
    public IReadOnlyList<NetTestIntervalRecord> Intervals { get; init; } = Array.Empty<NetTestIntervalRecord>();

    /// <summary>
    /// Gets, on <c>c</c>, the e2e lags after the warm-up; null on <c>p</c>.
    /// </summary>
    public NetTestLagInterval? E2e { get; init; }

    /// <summary>
    /// Gets, on <c>c</c>, the distinct symbols received; null on <c>p</c>.
    /// </summary>
    public long? SymbolsSeen { get; init; }

    /// <summary>
    /// Gets, on <c>p</c>, the publishing totals; null on <c>c</c>.
    /// </summary>
    public NetTestPublishSummary? Publish { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with a schedule, the slip of the last batch in nanoseconds; null otherwise.
    /// </summary>
    public long? SlipLastNanos { get; init; }

    /// <summary>
    /// Gets the runtime values at the start of the statistics.
    /// </summary>
    public NetTestTimedRuntime? FirstRuntime { get; init; }

    /// <summary>
    /// Gets the runtime values at the end of the statistics.
    /// </summary>
    public NetTestTimedRuntime? LastRuntime { get; init; }

    /// <summary>
    /// Gets the connectors read once at the end of the run, before the endpoints closed.
    /// </summary>
    public IReadOnlyList<MessageConnectorInfo> Connectors { get; init; } = Array.Empty<MessageConnectorInfo>();
}

/// <summary>
/// The end of a run: its status, the error text and the report.
/// </summary>
public sealed class NetTestRunResult
{
    /// <summary>
    /// Gets the status.
    /// </summary>
    public NetTestStatus Status { get; init; }

    /// <summary>
    /// Gets the text after <c>NetTest: </c> on stderr for a failed run; null for <c>ok</c> and a signal.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Gets the report.
    /// </summary>
    public NetTestRunReport Report { get; init; } = new();
}
