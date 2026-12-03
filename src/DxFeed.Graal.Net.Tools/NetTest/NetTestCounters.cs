// <copyright file="NetTestCounters.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Threading;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The two counter sets are written by the same threads and read together.
#pragma warning disable SA1402

/// <summary>
/// The cumulative counters of an instance: written by its generator or receiver, read by the statistics thread. The
/// nanoseconds are weighted by the records: on <c>p</c> each batch adds records times the time from the clock read of
/// the batch to the return of the publishing call (the fill and the call, never the wait of the limiter); on <c>c</c>
/// each event adds its lag with its sign.
/// </summary>
public sealed class NetTestInstanceCounters
{
    private long _records;
    private long _weightedNanos;

    /// <summary>
    /// Gets the records so far.
    /// </summary>
    public long Records =>
        Interlocked.Read(ref _records);

    /// <summary>
    /// Gets the weighted nanoseconds so far.
    /// </summary>
    public long WeightedNanos =>
        Interlocked.Read(ref _weightedNanos);

    /// <summary>
    /// Gets the totals now.
    /// </summary>
    /// <returns>The totals.</returns>
    public NetTestInstanceTotals Totals() =>
        new(Records, WeightedNanos);

    /// <summary>
    /// Adds records and their weighted nanoseconds.
    /// </summary>
    /// <param name="records">The records.</param>
    /// <param name="weightedNanos">The weighted nanoseconds.</param>
    public void Add(long records, long weightedNanos)
    {
        Interlocked.Add(ref _weightedNanos, weightedNanos);

        // The records last: a reader that sees them sees their time.
        Interlocked.Add(ref _records, records);
    }
}

/// <summary>
/// The counters of all generators of a run together: the publishing calls and the schedule slip.
/// </summary>
public sealed class NetTestPublishCounters
{
    private long _calls;
    private long _nanos;
    private long _slipLastNanos;
    private long _slipIntervalMaxNanos;
    private long _firstBatchEpochNanos;

    /// <summary>
    /// Gets the batches published.
    /// </summary>
    public long Calls =>
        Interlocked.Read(ref _calls);

    /// <summary>
    /// Gets the nanoseconds of the fills and publishing calls.
    /// </summary>
    public long Nanos =>
        Interlocked.Read(ref _nanos);

    /// <summary>
    /// Gets the slip of the last batch in nanoseconds, 0 when it was on time or there is no schedule.
    /// </summary>
    public long SlipLastNanos =>
        Interlocked.Read(ref _slipLastNanos);

    /// <summary>
    /// Gets the wall-clock time of the clock read of the first batch of any generator, the start of the warm-up on
    /// <c>p</c>; null before it.
    /// </summary>
    public long? FirstBatchEpochNanos
    {
        get
        {
            var time = Interlocked.Read(ref _firstBatchEpochNanos);
            return time == 0 ? null : time;
        }
    }

    /// <summary>
    /// Notes the slip of a batch.
    /// </summary>
    /// <param name="slipNanos">The slip in nanoseconds, not negative.</param>
    public void RecordSlip(long slipNanos)
    {
        Interlocked.Exchange(ref _slipLastNanos, slipNanos);
        long seen;
        do
        {
            seen = Interlocked.Read(ref _slipIntervalMaxNanos);
        }
        while (slipNanos > seen && Interlocked.CompareExchange(ref _slipIntervalMaxNanos, slipNanos, seen) != seen);
    }

    /// <summary>
    /// Notes the clock read of a batch; only the first one of the run counts.
    /// </summary>
    /// <param name="epochNanos">The wall-clock time.</param>
    public void RecordBatchStart(long epochNanos) =>
        Interlocked.CompareExchange(ref _firstBatchEpochNanos, epochNanos, 0);

    /// <summary>
    /// Notes a publishing call.
    /// </summary>
    /// <param name="nanos">The nanoseconds of its fill and call.</param>
    public void RecordCall(long nanos)
    {
        Interlocked.Add(ref _nanos, nanos);
        Interlocked.Increment(ref _calls);
    }

    /// <summary>
    /// Takes the largest slip since the previous call, which starts a new interval.
    /// </summary>
    /// <returns>The slip in nanoseconds.</returns>
    public long TakeIntervalSlipMax() =>
        Interlocked.Exchange(ref _slipIntervalMaxNanos, 0);
}
