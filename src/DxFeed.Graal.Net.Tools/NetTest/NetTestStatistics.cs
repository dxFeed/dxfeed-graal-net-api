// <copyright file="NetTestStatistics.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Api;
using static DxFeed.Graal.Net.Tools.NetTest.NetTestUnits;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The records of one statistics period and the reporter that fills them go together.
#pragma warning disable SA1402

/// <summary>
/// The cumulative counters of one instance.
/// </summary>
/// <param name="Records">The records.</param>
/// <param name="WeightedNanos">The weighted nanoseconds, see <see cref="NetTestInstanceCounters"/>.</param>
public readonly record struct NetTestInstanceTotals(long Records, long WeightedNanos);

/// <summary>
/// What the statistics thread reads once per tick: the counters of the instances, one snapshot of the connectors and
/// one of the runtime. The text, the summary and the watchdog all take their values from it.
/// </summary>
public sealed class NetTestSample
{
    /// <summary>
    /// Gets the totals of the instances, in order.
    /// </summary>
    public IReadOnlyList<NetTestInstanceTotals> Instances { get; init; } = Array.Empty<NetTestInstanceTotals>();

    /// <summary>
    /// Gets the open connections of the connectors of all instances. After a failed connector snapshot it is the
    /// count of the previous one, so that a failure never reads as "no connections".
    /// </summary>
    public int Connections { get; init; }

    /// <summary>
    /// Gets the open connections of each instance, from the same snapshot as <see cref="Connections"/>.
    /// </summary>
    public IReadOnlyList<int> InstanceConnections { get; init; } = Array.Empty<int>();

    /// <summary>
    /// Gets the connectors of all instances, or null when the snapshot failed.
    /// </summary>
    public IReadOnlyList<MessageConnectorInfo>? Connectors { get; init; }

    /// <summary>
    /// Gets the runtime values; absent values when the read failed, which print as <c>n/a</c>.
    /// </summary>
    public NetTestRuntimeSample Runtime { get; init; }
}

/// <summary>
/// The record of one interval of the reporter, printed or not: what the summary file keeps per interval. The bounds
/// are on the wall clock. The intervals of a run cover it without a gap, and their records add up to the records of
/// the run.
/// </summary>
public sealed class NetTestIntervalRecord
{
    /// <summary>
    /// Gets the start of the interval in nanoseconds since the epoch.
    /// </summary>
    public long StartEpochNanos { get; init; }

    /// <summary>
    /// Gets the end of the interval in nanoseconds since the epoch.
    /// </summary>
    public long EndEpochNanos { get; init; }

    /// <summary>
    /// Gets a value indicating whether the interval belongs to the warm-up.
    /// </summary>
    public bool Warmup { get; init; }

    /// <summary>
    /// Gets the records of the interval.
    /// </summary>
    public long Records { get; init; }

    /// <summary>
    /// Gets the records per second over the real length of the interval.
    /// </summary>
    public long Rate { get; init; }

    /// <summary>
    /// Gets, on <c>c</c> with records, the mean e2e lag of the interval in nanoseconds, divided toward zero.
    /// </summary>
    public long? LagMeanNs { get; init; }

    /// <summary>
    /// Gets, on <c>c</c> with records, the median e2e lag.
    /// </summary>
    public long? LagP50Ns { get; init; }

    /// <summary>
    /// Gets, on <c>c</c> with records, the 99th percentile of the e2e lag.
    /// </summary>
    public long? LagP99Ns { get; init; }

    /// <summary>
    /// Gets, on <c>c</c> with records, the largest e2e lag.
    /// </summary>
    public long? LagMaxNs { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with records, the fill and publishing call per event in nanoseconds.
    /// </summary>
    public long? PublishNsPerEvent { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with a schedule, the largest slip of the interval in nanoseconds.
    /// </summary>
    public long? SlipMaxNs { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with a schedule, the slip at the end of the interval in nanoseconds.
    /// </summary>
    public long? SlipEndNs { get; init; }

    /// <summary>
    /// Gets the open connections at the end of the interval.
    /// </summary>
    public int Connections { get; init; }
}

/// <summary>
/// What the reporter takes from the live counters once at the end of each interval, besides the cumulative sample: the
/// values that reset or that are not totals of the instances.
/// </summary>
public sealed class NetTestIntervalTaken
{
    /// <summary>
    /// Gets the wall-clock time where the warm-up starts: the first grant on <c>p</c>, the first record on <c>c</c>;
    /// null before it, so that every interval before it is warm-up.
    /// </summary>
    public long? WarmupStartEpochNanos { get; init; }

    /// <summary>
    /// Gets, on <c>p</c>, the cumulative nanoseconds of the fills and publishing calls of all generators.
    /// </summary>
    public long PublishNanosTotal { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with a schedule, the largest slip since the previous interval; null without a schedule.
    /// </summary>
    public long? SlipMaxNanos { get; init; }

    /// <summary>
    /// Gets, on <c>p</c> with a schedule, the slip of the last batch; null without a schedule.
    /// </summary>
    public long? SlipEndNanos { get; init; }

    /// <summary>
    /// Gets, on <c>c</c>, the lags of the interval.
    /// </summary>
    public NetTestLagInterval? Lags { get; init; }
}

/// <summary>
/// A runtime sample with the wall-clock time where it was read.
/// </summary>
/// <param name="Sample">The sample.</param>
/// <param name="EpochNanos">The time in nanoseconds since the epoch.</param>
public readonly record struct NetTestTimedRuntime(NetTestRuntimeSample Sample, long EpochNanos);

/// <summary>
/// What the reporter leaves for the summary after the stop.
/// </summary>
public sealed class NetTestReporterOutcome
{
    /// <summary>
    /// Gets every interval from the start of the reporter to its stop, in order.
    /// </summary>
    public List<NetTestIntervalRecord> Intervals { get; } = new();

    /// <summary>
    /// Gets, on <c>c</c>, the lags of the measured intervals (after the warm-up); empty on <c>p</c>.
    /// </summary>
    public NetTestLagInterval E2e { get; } = new();

    /// <summary>
    /// Gets or sets the runtime values at the start of the reporter.
    /// </summary>
    public NetTestTimedRuntime? FirstRuntime { get; set; }

    /// <summary>
    /// Gets or sets the runtime values at the stop of the reporter.
    /// </summary>
    public NetTestTimedRuntime? LastRuntime { get; set; }
}

/// <summary>
/// The statistics of NetTest: the lines of both sides, printed on the ticks aligned to the wall clock, and the interval
/// records that the reporter keeps for the summary. It runs on one dedicated thread, so the calls into the library
/// that read the connectors and the runtime come from that thread only.
/// </summary>
public sealed class NetTestReporter
{
    private const long MinLastBlockNanos = 1_000_000_000;

    private readonly NetTestMode _side;
    private readonly string _name;
    private readonly long _periodNanos;
    private readonly long? _warmupMillis;
    private readonly INetTestClock _clock;
    private readonly NetTestStop _stop;
    private readonly Func<NetTestSample> _source;
    private readonly Func<NetTestIntervalTaken> _takeInterval;
    private readonly Action<string> _sink;
    private readonly NetTestReporterOutcome _outcome = new();
    private NetTestSample _intervalStart = new();
    private long _publishNanosTotal;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestReporter"/> class.
    /// </summary>
    /// <param name="side">The side: the label of the lines and the meaning of the lag.</param>
    /// <param name="name">The name of the run.</param>
    /// <param name="periodMs">The statistics period in milliseconds.</param>
    /// <param name="warmupMs">The warm-up in milliseconds; null for none.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="stop">The stop of the reporter: it ends the loop, and the last block follows.</param>
    /// <param name="source">Reads the sample; called once per tick, on the thread of the reporter.</param>
    /// <param name="takeInterval">Takes the values of an interval; called once per interval after its sample.</param>
    /// <param name="sink">Takes the text of a block with the runtime line, written as one string.</param>
    public NetTestReporter(
        NetTestMode side,
        string name,
        long periodMs,
        long? warmupMs,
        INetTestClock clock,
        NetTestStop stop,
        Func<NetTestSample> source,
        Func<NetTestIntervalTaken> takeInterval,
        Action<string> sink)
    {
        _side = side;
        _name = name;
        _periodNanos = Math.Max(1, periodMs) * NanosPerMilli;
        _warmupMillis = warmupMs;
        _clock = clock;
        _stop = stop;
        _source = source;
        _takeInterval = takeInterval;
        _sink = sink;
    }

    /// <summary>
    /// Gets the hook called with every sample the reporter reads, on its thread, after the tick is processed.
    /// </summary>
    public Action<NetTestSample>? OnSample { get; init; }

    /// <summary>
    /// Gets the hook called on the thread of the reporter at the end of every interval, with the sample and the values
    /// taken for the interval (the lags of <c>c</c> since the previous interval); the run renders the metrics there.
    /// </summary>
    public Action<NetTestSample, NetTestIntervalTaken>? OnInterval { get; init; }

    /// <summary>
    /// Tells whether an interval belongs to the warm-up: when the warm-up has not started, or the interval started
    /// before its end. An interval that overlaps the end counts as warm-up.
    /// </summary>
    /// <param name="warmupNanos">The length of the warm-up.</param>
    /// <param name="warmupStartEpochNanos">The start of the warm-up, null before it.</param>
    /// <param name="intervalStartNanos">The start of the interval.</param>
    /// <returns>True for a warm-up interval.</returns>
    public static bool IsWarmupInterval(long warmupNanos, long? warmupStartEpochNanos, long intervalStartNanos) =>
        warmupStartEpochNanos is not { } start || intervalStartNanos < start + warmupNanos;

    /// <summary>
    /// Runs until the stop of the reporter. Sleeps to the next wall-clock multiple of the period and prints the
    /// deltas against the previous tick; the first tick only starts the count and prints nothing. At the stop it
    /// prints the partial period since the last tick (or since the start) at its real length, unless it is shorter
    /// than one second. Every interval is recorded, printed or not, so the records cover the whole run.
    /// </summary>
    /// <returns>The intervals and totals for the summary.</returns>
    public NetTestReporterOutcome Run()
    {
        var previous = _source();
        var previousTime = _clock.UtcNanos();
        _outcome.FirstRuntime = new NetTestTimedRuntime(previous.Runtime, previousTime);
        OnSample?.Invoke(previous);
        var primed = false;

        // The next tick is always after the current time, so a late wake-up never moves the later ticks.
        while (SleepUntil((_clock.UtcNanos() / _periodNanos + 1) * _periodNanos))
        {
            var current = _source();
            var currentTime = _clock.UtcNanos();
            if (primed)
            {
                Print(previous, current, currentTime - previousTime);
            }

            var taken = _takeInterval();
            Push(current, previousTime, currentTime, taken);
            OnInterval?.Invoke(current, taken);
            OnSample?.Invoke(current);
            primed = true;
            previous = current;
            previousTime = currentTime;
        }

        var last = _source();
        var lastTime = _clock.UtcNanos();

        // A shorter last block is mostly the noise of its few batches.
        if (lastTime - previousTime >= MinLastBlockNanos)
        {
            Print(previous, last, lastTime - previousTime);
        }

        var lastTaken = _takeInterval();
        Push(last, previousTime, lastTime, lastTaken);
        OnInterval?.Invoke(last, lastTaken);
        OnSample?.Invoke(last);
        _outcome.LastRuntime = new NetTestTimedRuntime(last.Runtime, lastTime);
        return _outcome;
    }

    private static NetTestInstanceSample[] Deltas(NetTestSample previous, NetTestSample current)
    {
        var deltas = new NetTestInstanceSample[current.Instances.Count];
        for (var i = 0; i < deltas.Length; i++)
        {
            var now = current.Instances[i];
            deltas[i] = i < previous.Instances.Count
                ? new NetTestInstanceSample(now.Records - previous.Instances[i].Records, now.WeightedNanos - previous.Instances[i].WeightedNanos)
                : new NetTestInstanceSample(now.Records, now.WeightedNanos);
        }

        return deltas;
    }

    /// <summary>
    /// Sleeps until the wall-clock time; false when the stop came first.
    /// </summary>
    private bool SleepUntil(long epochNanos)
    {
        while (true)
        {
            if (_stop.IsRequested)
            {
                return false;
            }

            var left = epochNanos - _clock.UtcNanos();
            if (left <= 0)
            {
                return true;
            }

            // Whole milliseconds, rounded up, in steps of at most a second so that a step of the wall clock is noticed.
            var millis = Math.Min(1000, (left + NanosPerMilli - 1) / NanosPerMilli);
            _stop.Wait(TimeSpan.FromMilliseconds(millis));
        }
    }

    private void Print(NetTestSample previous, NetTestSample current, long lengthNanos)
    {
        var lines = NetTestLines.StatisticsLines(_side, _name, lengthNanos, current.Connections, Deltas(previous, current));

        // The block and its runtime line are one string, so that no other output comes between them.
        var text = NetTestLines.ToSingleWrite(lines, Environment.NewLine) +
                   NetTestLines.RuntimeLine(_name, lengthNanos, previous.Runtime, current.Runtime) + Environment.NewLine;
        _sink(text);
    }

    private void Push(NetTestSample current, long startNanos, long endNanos, NetTestIntervalTaken taken)
    {
        var warmup = _warmupMillis is { } millis &&
                     IsWarmupInterval(millis * NanosPerMilli, taken.WarmupStartEpochNanos, startNanos);
        var length = endNanos - startNanos;
        var records = 0L;
        foreach (var delta in Deltas(_intervalStart, current))
        {
            records += delta.Records;
        }

        long? lagMean = null, lagP50 = null, lagP99 = null, lagMax = null, publishPerEvent = null;
        if (_side == NetTestMode.Producer)
        {
            if (records > 0)
            {
                publishPerEvent = (taken.PublishNanosTotal - _publishNanosTotal) / records;
            }

            _publishNanosTotal = taken.PublishNanosTotal;
        }
        else if (taken.Lags is { Stats.Count: > 0 } lags)
        {
            // Divided toward zero, as the specification wants for a negative sum.
            lagMean = lags.Stats.Sum / lags.Stats.Count;
            lagP50 = lags.Histogram.ValueAtPercentile(50.0);
            lagP99 = lags.Histogram.ValueAtPercentile(99.0);
            lagMax = lags.Stats.Max;
            if (!warmup)
            {
                _outcome.E2e.Add(lags);
            }
        }

        _outcome.Intervals.Add(new NetTestIntervalRecord
        {
            StartEpochNanos = startNanos,
            EndEpochNanos = endNanos,
            Warmup = warmup,
            Records = records,
            Rate = RatePerSecond(records, length),
            LagMeanNs = lagMean,
            LagP50Ns = lagP50,
            LagP99Ns = lagP99,
            LagMaxNs = lagMax,
            PublishNsPerEvent = publishPerEvent,
            SlipMaxNs = taken.SlipMaxNanos,
            SlipEndNs = taken.SlipEndNanos,
            Connections = current.Connections,
        });
        _intervalStart = current;
    }
}
