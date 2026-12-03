// <copyright file="NetTestClock.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The clocks of a run: the wall clock for the times that travel in events and the intervals, a monotonic clock for
/// the schedule, the slip and the elapsed times.
/// </summary>
public interface INetTestClock
{
    /// <summary>
    /// Gets the wall clock in nanoseconds since the Unix epoch.
    /// </summary>
    /// <returns>The time.</returns>
    long UtcNanos();

    /// <summary>
    /// Gets a monotonic time in nanoseconds; only differences are meaningful.
    /// </summary>
    /// <returns>The time.</returns>
    long MonotonicNanos();
}

/// <summary>
/// The system clocks. <see cref="DateTime.UtcNow"/> reads the precise system time on the supported platforms, so
/// the nanosecond part of an event is a multiple of 100.
/// </summary>
public sealed class NetTestClock : INetTestClock
{
    /// <summary>
    /// The only instance.
    /// </summary>
    public static readonly NetTestClock Instance = new();

    private NetTestClock()
    {
    }

    /// <inheritdoc/>
    public long UtcNanos() =>
        (DateTime.UtcNow.Ticks - DateTime.UnixEpoch.Ticks) * 100;

    /// <inheritdoc/>
    public long MonotonicNanos() =>
        Stopwatch.Frequency == 1_000_000_000
            ? Stopwatch.GetTimestamp()
            : (long)((Int128)Stopwatch.GetTimestamp() * 1_000_000_000 / Stopwatch.Frequency);
}
