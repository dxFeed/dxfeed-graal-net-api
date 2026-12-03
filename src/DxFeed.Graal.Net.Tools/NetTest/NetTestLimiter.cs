// <copyright file="NetTestLimiter.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The schedule that all generators of a run share. The total rate is in events per second and is granted in whole
/// batches: from the first grant <c>t0</c>, batch <c>k</c>, counted over all generators from 0, is due at
/// <c>T(k) = t0 + k * batch / rate</c>. A generator that is ahead sleeps until <c>T(k)</c> on the stop event, so it
/// never busy-waits and wakes at the stop. A generator that is behind gets its batch at once and catches up without a
/// bound; no batch is dropped. The first grant sets <c>t0</c>, so an idle start gives no burst.
/// </summary>
public sealed class NetTestLimiter
{
    private const long NanosPerSecond = 1_000_000_000;
    private const long NanosPerMilli = 1_000_000;

    private readonly object _lock = new();
    private readonly long _rate;
    private readonly int _batch;
    private readonly NetTestStop _stop;
    private readonly INetTestClock _clock;
    private readonly Func<TimeSpan, bool> _wait;
    private bool _started;
    private long _start;
    private long _next;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestLimiter"/> class.
    /// </summary>
    /// <param name="ratePerSecond">The total events per second, positive.</param>
    /// <param name="batch">The events of a batch, positive.</param>
    /// <param name="stop">The stop that ends a wait.</param>
    /// <param name="clock">The clock; only its monotonic time is used.</param>
    /// <param name="wait">
    /// The sleep, true when the stop came; <see cref="NetTestStop.Wait(TimeSpan)"/> by default. A test replaces it.
    /// </param>
    public NetTestLimiter(
        long ratePerSecond,
        int batch,
        NetTestStop stop,
        INetTestClock clock,
        Func<TimeSpan, bool>? wait = null)
    {
        if (ratePerSecond < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(ratePerSecond), "The rate must be positive.");
        }

        if (batch < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(batch), "The batch must be positive.");
        }

        _rate = ratePerSecond;
        _batch = batch;
        _stop = stop;
        _clock = clock;
        _wait = wait ?? stop.Wait;
    }

    /// <summary>
    /// Gets the due time <c>T(k)</c> of batch <paramref name="k"/> of a schedule that started at
    /// <paramref name="start"/>, in monotonic nanoseconds.
    /// </summary>
    /// <param name="start">The time of the first grant.</param>
    /// <param name="k">The number of the batch, from 0.</param>
    /// <returns>The due time.</returns>
    public long Due(long start, long k) =>
        start + (long)((Int128)k * _batch * NanosPerSecond / _rate);

    /// <summary>
    /// Takes the next batch of the schedule and waits until it is due.
    /// </summary>
    /// <returns>
    /// The due time <c>T(k)</c> in monotonic nanoseconds, which the caller takes as the reference of the slip; null,
    /// after taking the batch, when the stop comes first. The first call sets <c>t0</c> and returns at once.
    /// </returns>
    public long? Acquire()
    {
        long due;
        lock (_lock)
        {
            if (!_started)
            {
                _start = _clock.MonotonicNanos();
                _started = true;
            }

            due = Due(_start, _next++);
        }

        while (!_stop.IsRequested)
        {
            var left = due - _clock.MonotonicNanos();
            if (left <= 0)
            {
                return due;
            }

            // Whole milliseconds, rounded up: a wait of less than one would not sleep at all and spin.
            if (_wait(TimeSpan.FromMilliseconds((left + NanosPerMilli - 1) / NanosPerMilli)))
            {
                break;
            }
        }

        return null;
    }
}
