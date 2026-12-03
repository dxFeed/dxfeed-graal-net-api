// <copyright file="NetTestReceiver.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Threading;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The state that the receivers of a run share is read and written only by them.
#pragma warning disable SA1402

/// <summary>
/// What the receivers of all consumer instances share: the check of the nanosecond part, the times of the records for
/// the warm-up and the watchdog, and the distinct symbols seen. The receivers write it on the threads of the SDK.
/// </summary>
public sealed class NetTestConsumerShared
{
    /// <summary>
    /// The consumer stops with <c>nano_missing</c> when this many first events all have the nanosecond part 0.
    /// </summary>
    public const int NanoCheckEvents = 1000;

    private readonly object _nanoLock = new();
    private readonly object _recordersLock = new();
    private readonly List<NetTestLagRecorder> _recorders = new();
    private readonly NetTestStop _stop;
    private readonly bool _nanoCheckEnabled;
    private int _nanoPending;
    private int _nanoMissing;
    private int _nanoChecked;
    private bool _nanoSeen;
    private long _symbolsSeen;
    private long _firstRecordEpochNanos;
    private long _lastRecordMonotonicNanos;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestConsumerShared"/> class.
    /// </summary>
    /// <param name="stop">The stop that a failed check requests.</param>
    /// <param name="nanoCheck">Whether the first events are checked for the nanosecond part.</param>
    public NetTestConsumerShared(NetTestStop stop, bool nanoCheck)
    {
        _stop = stop;
        _nanoCheckEnabled = nanoCheck;
        _nanoPending = nanoCheck ? 1 : 0;
    }

    /// <summary>
    /// Gets a value indicating whether the events still need to be checked for the nanosecond part.
    /// </summary>
    public bool NanoPending =>
        Volatile.Read(ref _nanoPending) != 0;

    /// <summary>
    /// Gets a value indicating whether the first events all lacked the nanosecond part.
    /// </summary>
    public bool NanoMissing =>
        Volatile.Read(ref _nanoMissing) != 0;

    /// <summary>
    /// Gets the distinct symbols received by all instances.
    /// </summary>
    public long SymbolsSeen =>
        Interlocked.Read(ref _symbolsSeen);

    /// <summary>
    /// Gets the wall-clock time of the first receive call with records, the start of the warm-up; null before it.
    /// </summary>
    public long? FirstRecordEpochNanos
    {
        get
        {
            var time = Interlocked.Read(ref _firstRecordEpochNanos);
            return time == 0 ? null : time;
        }
    }

    /// <summary>
    /// Gets the monotonic time of the last receive call with records; 0 before the first one.
    /// </summary>
    public long LastRecordMonotonicNanos =>
        Interlocked.Read(ref _lastRecordMonotonicNanos);

    /// <summary>
    /// Creates the lag recorder of a new instance; the statistics thread takes it with the others.
    /// </summary>
    /// <returns>The recorder.</returns>
    public NetTestLagRecorder NewLagRecorder()
    {
        var recorder = new NetTestLagRecorder();
        lock (_recordersLock)
        {
            _recorders.Add(recorder);
        }

        return recorder;
    }

    /// <summary>
    /// Takes the e2e lags of the current period of all instances and starts the next one.
    /// </summary>
    /// <returns>The lags.</returns>
    public NetTestLagInterval TakeLags()
    {
        NetTestLagRecorder[] recorders;
        lock (_recordersLock)
        {
            recorders = _recorders.ToArray();
        }

        var total = new NetTestLagInterval();
        foreach (var recorder in recorders)
        {
            total.Add(recorder.Take());
        }

        return total;
    }

    internal void NoteSymbolSeen() =>
        Interlocked.Increment(ref _symbolsSeen);

    internal void NoteRecords(long epochNanos, long monotonicNanos)
    {
        Interlocked.CompareExchange(ref _firstRecordEpochNanos, epochNanos, 0);

        // 0 means "no record yet", so the stored time is never 0.
        Interlocked.Exchange(ref _lastRecordMonotonicNanos, monotonicNanos == 0 ? 1 : monotonicNanos);
    }

    /// <summary>
    /// Counts the nanosecond parts of the events of one receive call, in their order, up to
    /// <see cref="NanoCheckEvents"/> in all.
    /// </summary>
    /// <param name="nanoParts">The parts.</param>
    /// <returns>True when this call completed the check with every part 0, and the stop was requested.</returns>
    internal bool CheckNano(List<int> nanoParts)
    {
        lock (_nanoLock)
        {
            if (!_nanoCheckEnabled || !NanoPending)
            {
                return false;
            }

            foreach (var part in nanoParts)
            {
                if (_nanoChecked >= NanoCheckEvents)
                {
                    break;
                }

                _nanoChecked++;
                _nanoSeen |= part != 0;
            }

            if (_nanoSeen)
            {
                Volatile.Write(ref _nanoPending, 0);
                return false;
            }

            if (_nanoChecked >= NanoCheckEvents)
            {
                Volatile.Write(ref _nanoPending, 0);
                Volatile.Write(ref _nanoMissing, 1);
                _stop.Request();
                return true;
            }

            return false;
        }
    }
}

/// <summary>
/// The receiver of one consumer instance: takes the events of a listener call (or of a poll), measures the e2e lag of
/// each against one clock read of the call and counts the records.
/// </summary>
public sealed class NetTestReceiver
{
    private readonly NetTestConsumerShared _shared;
    private readonly NetTestInstanceCounters _counters;
    private readonly NetTestEventKind _kind;
    private readonly INetTestClock _clock;
    private readonly NetTestLagRecorder _lags;
    private readonly HashSet<string> _unseen;
    private readonly List<int> _nanoParts = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestReceiver"/> class.
    /// </summary>
    /// <param name="shared">The state shared by the receivers of the run.</param>
    /// <param name="counters">The counters of the instance.</param>
    /// <param name="kind">The event type that the instance receives.</param>
    /// <param name="slice">The symbols of the instance, the distinct ones of which are counted as seen.</param>
    /// <param name="clock">The clock.</param>
    public NetTestReceiver(
        NetTestConsumerShared shared,
        NetTestInstanceCounters counters,
        NetTestEventKind kind,
        IEnumerable<string> slice,
        INetTestClock clock)
    {
        _shared = shared;
        _counters = counters;
        _kind = kind;
        _clock = clock;
        _lags = shared.NewLagRecorder();
        _unseen = new HashSet<string>(slice, StringComparer.Ordinal);
    }

    /// <summary>
    /// Gets the time of a Trade or a TimeAndSale in nanoseconds since the epoch: its time packed with the sequence (the
    /// seconds in bits 32 to 63, the milliseconds in bits 22 to 31) plus the nanosecond part.
    /// </summary>
    /// <param name="packedTime">The time-and-sequence field of a Trade or the index of a TimeAndSale.</param>
    /// <param name="nanoPart">The nanosecond part.</param>
    /// <returns>The time.</returns>
    public static long PackedTimeNanos(long packedTime, int nanoPart)
    {
        var millis = ((long)((ulong)packedTime >> 32) * 1000) + ((packedTime >> 22) & 0x3FF);
        return (millis * 1_000_000) + nanoPart;
    }

    /// <summary>
    /// Takes the events of one listener call. The clock is read once per call.
    /// </summary>
    /// <param name="events">The events.</param>
    public void OnEvents(IEnumerable<IEventType> events)
    {
        var now = _clock.UtcNanos();
        var nanoPending = _shared.NanoPending;
        _nanoParts.Clear();
        long count = 0;
        long sum = 0;

        // The lags of the call go in under one lock of the recorder of this instance, which only the statistics
        // thread shares.
        lock (_lags.Gate)
        {
            var interval = _lags.Current;
            foreach (var @event in events)
            {
                if (!TryGetTime(@event, out var timeNanos, out var nanoPart))
                {
                    continue;
                }

                // A negative lag keeps its sign in the sums; the histogram takes it as 0.
                var lag = now - timeNanos;
                interval.Record(lag);
                count++;
                sum = unchecked(sum + lag);
                if (_unseen.Count > 0 && @event.EventSymbol is { } symbol && _unseen.Remove(symbol))
                {
                    _shared.NoteSymbolSeen();
                }

                if (nanoPending)
                {
                    _nanoParts.Add(nanoPart);
                }
            }
        }

        if (count == 0)
        {
            return;
        }

        _counters.Add(count, sum);
        _shared.NoteRecords(now, _clock.MonotonicNanos());
        if (nanoPending)
        {
            _shared.CheckNano(_nanoParts);
        }
    }

    /// <summary>
    /// Gets the time of an event in nanoseconds since the epoch and its nanosecond part; false for an event of
    /// another type than the instance receives.
    /// </summary>
    private bool TryGetTime(IEventType @event, out long timeNanos, out int nanoPart)
    {
        switch (_kind)
        {
            case NetTestEventKind.Trade when @event is Trade trade:
                nanoPart = trade.TimeNanoPart;
                timeNanos = PackedTimeNanos(trade.TimeSequence, nanoPart);
                return true;
            case NetTestEventKind.TimeAndSale when @event is TimeAndSale sale:
                nanoPart = sale.TimeNanoPart;
                timeNanos = PackedTimeNanos(sale.Index, nanoPart);
                return true;
            case NetTestEventKind.Quote when @event is Quote quote:
                // The seconds of the later of the bid and the ask time, with the milliseconds of the field that
                // carries them with the sequence.
                nanoPart = quote.TimeNanoPart;
                timeNanos = quote.TimeNanos;
                return true;
            default:
                timeNanos = 0;
                nanoPart = 0;
                return false;
        }
    }
}
