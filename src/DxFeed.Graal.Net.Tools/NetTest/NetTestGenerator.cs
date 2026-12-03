// <copyright file="NetTestGenerator.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The generator loop of one instance, the batch of the specification (section "Rate limit and schedule"): wait for
/// the batch of the schedule, read the clock once, fill the batch, publish it, read the elapsed time.
/// </summary>
public sealed class NetTestGenerator
{
    private readonly NetTestEventPool _pool;
    private readonly int _batch;
    private readonly bool _reuse;
    private readonly NetTestLimiter? _limiter;
    private readonly NetTestStop _stop;
    private readonly NetTestInstanceCounters _counters;
    private readonly NetTestPublishCounters _publish;
    private readonly INetTestClock _clock;
    private readonly Action<IEventType[]> _send;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestGenerator"/> class.
    /// </summary>
    /// <param name="pool">The event pool of the instance.</param>
    /// <param name="batch">The events of a batch.</param>
    /// <param name="reuse">Whether the batch array and the pool events are reused.</param>
    /// <param name="limiter">The schedule shared by all generators; null runs flat out, without a slip.</param>
    /// <param name="stop">The stop.</param>
    /// <param name="counters">The counters of the instance.</param>
    /// <param name="publish">The counters of all generators.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="send">The publishing call; it may throw, which ends the loop.</param>
    public NetTestGenerator(
        NetTestEventPool pool,
        int batch,
        bool reuse,
        NetTestLimiter? limiter,
        NetTestStop stop,
        NetTestInstanceCounters counters,
        NetTestPublishCounters publish,
        INetTestClock clock,
        Action<IEventType[]> send)
    {
        _pool = pool;
        _batch = batch;
        _reuse = reuse;
        _limiter = limiter;
        _stop = stop;
        _counters = counters;
        _publish = publish;
        _clock = clock;
        _send = send;
    }

    /// <summary>
    /// Runs until the stop is requested or the publishing call throws; the exception is not caught here, and the
    /// batch it failed on is not counted.
    /// </summary>
    public void Run()
    {
        // A reused batch keeps its array, and with it the events of the pool; otherwise each batch is new.
        var reused = _reuse ? new IEventType[_batch] : null;
        while (!_stop.IsRequested)
        {
            // (1) The wait for the batch of the schedule.
            long? due = null;
            if (_limiter != null)
            {
                due = _limiter.Acquire();
                if (due == null)
                {
                    break;
                }
            }

            // (2) One clock read: the monotonic clock for the slip and the elapsed time, the wall clock for the events.
            var start = _clock.MonotonicNanos();
            var epochNanos = _clock.UtcNanos();
            if (due is { } dueTime)
            {
                _publish.RecordSlip(Math.Max(0, start - dueTime));
            }

            _publish.RecordBatchStart(epochNanos);

            // (3) The fill and (4) the publishing call.
            var batch = reused ?? new IEventType[_batch];
            _pool.Fill(batch, _batch, _reuse, epochNanos);
            _send(batch);

            // (5) The elapsed time of (3) and (4).
            var elapsed = _clock.MonotonicNanos() - start;
            _counters.Add(_batch, _batch * elapsed);
            _publish.RecordCall(elapsed);
        }
    }
}
