// <copyright file="NetTestLag.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;

namespace DxFeed.Graal.Net.Tools.NetTest;

// The lag statistics are a mutable struct that the receivers update in place on the hot path: fields, not properties.
#pragma warning disable CA1051

// File May Only Contain A Single Type. The statistics of a period and the object that collects them go together.
#pragma warning disable SA1402

/// <summary>
/// The e2e lags of a period with their signs: the count, the negative ones among them, the sum and the largest. The
/// largest is valid when the count is not 0.
/// </summary>
public struct NetTestLagStats
{
    /// <summary>
    /// The lags.
    /// </summary>
    public long Count;

    /// <summary>
    /// The lags below 0.
    /// </summary>
    public long Negative;

    /// <summary>
    /// The sum of the lags in nanoseconds, with their signs.
    /// </summary>
    public long Sum;

    /// <summary>
    /// The largest lag in nanoseconds.
    /// </summary>
    public long Max;

    /// <summary>
    /// Adds one lag.
    /// </summary>
    /// <param name="lag">The lag in nanoseconds with its sign.</param>
    public void Add(long lag)
    {
        Max = Count == 0 ? lag : Math.Max(Max, lag);
        Sum = unchecked(Sum + lag);
        Count++;
        if (lag < 0)
        {
            Negative++;
        }
    }

    /// <summary>
    /// Adds the lags of another period.
    /// </summary>
    /// <param name="other">The statistics to add.</param>
    public void Add(in NetTestLagStats other)
    {
        if (other.Count == 0)
        {
            return;
        }

        Max = Count == 0 ? other.Max : Math.Max(Max, other.Max);
        Sum = unchecked(Sum + other.Sum);
        Negative += other.Negative;
        Count += other.Count;
    }
}

/// <summary>
/// The e2e lags of one period: their statistics and their histogram, where a negative lag enters as 0.
/// </summary>
public sealed class NetTestLagInterval
{
    /// <summary>
    /// The statistics.
    /// </summary>
    public NetTestLagStats Stats;

    /// <summary>
    /// Gets the histogram of the lags.
    /// </summary>
    public NetTestHistogram Histogram { get; } = new();

    /// <summary>
    /// Records one lag.
    /// </summary>
    /// <param name="lag">The lag in nanoseconds with its sign.</param>
    public void Record(long lag)
    {
        Histogram.Record(lag);
        Stats.Add(lag);
    }

    /// <summary>
    /// Adds the lags of another period, as if they were recorded here.
    /// </summary>
    /// <param name="other">The period to add.</param>
    public void Add(NetTestLagInterval other)
    {
        Histogram.Add(other.Histogram);
        Stats.Add(other.Stats);
    }
}

/// <summary>
/// The e2e lags of the current period of one consumer instance: its listener records them, the statistics thread takes
/// them at the end of the period.
/// </summary>
public sealed class NetTestLagRecorder
{
    private NetTestLagInterval _current = new();

    /// <summary>
    /// Gets the object to lock for the recording of one listener call, so that a call goes into one period.
    /// </summary>
    public object Gate { get; } = new();

    /// <summary>
    /// Gets the period being recorded; use it under <see cref="Gate"/>.
    /// </summary>
    public NetTestLagInterval Current =>
        _current;

    /// <summary>
    /// Takes the lags of the period and starts the next one.
    /// </summary>
    /// <returns>The period that ended.</returns>
    public NetTestLagInterval Take()
    {
        // The new histogram is allocated outside the lock: the listener waits for the lock.
        var next = new NetTestLagInterval();
        lock (Gate)
        {
            var taken = _current;
            _current = next;
            return taken;
        }
    }
}
