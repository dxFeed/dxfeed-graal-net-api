// <copyright file="LimiterTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the schedule of the limiter, <c>T(k) = t0 + k * batch / rate</c>, on a clock that the test moves.
/// </summary>
[TestFixture]
public class LimiterTest
{
    private const long Millisecond = 1_000_000;

    [Test]
    public void TheDueTimeOfABatchIsOnTheScheduleOfTheRate()
    {
        using var stop = new NetTestStop();
        var limiter = new NetTestLimiter(1000, 100, stop, new FakeClock());
        Assert.Multiple(() =>
        {
            Assert.That(limiter.Due(5, 0), Is.EqualTo(5));
            Assert.That(limiter.Due(0, 10), Is.EqualTo(1_000_000_000));
            Assert.That(limiter.Due(0, 1), Is.EqualTo(100 * Millisecond));
        });
    }

    [Test]
    public void TheDueTimeDoesNotOverflowForALongRunAtAHighRate()
    {
        using var stop = new NetTestStop();
        var limiter = new NetTestLimiter(1_000_000_000, 1, stop, new FakeClock());

        // 10^15 batches of one event at 10^9 per second: the product with 10^9 passes 2^63 in 64 bits.
        Assert.That(limiter.Due(0, 1_000_000_000_000_000), Is.EqualTo(1_000_000_000_000_000));
    }

    [Test]
    public void TheFirstBatchIsGrantedAtOnceAndTheNextOnesWaitForTheirTime()
    {
        using var stop = new NetTestStop();
        var clock = new FakeClock { Now = 7 * Millisecond };
        var waits = new List<TimeSpan>();
        var limiter = new NetTestLimiter(
            1000,
            100,
            stop,
            clock,
            wait =>
            {
                waits.Add(wait);
                clock.Now += (long)(wait.TotalMilliseconds * Millisecond);
                return false;
            });

        var first = limiter.Acquire();
        var second = limiter.Acquire();
        var third = limiter.Acquire();
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(7 * Millisecond));
            Assert.That(second, Is.EqualTo(107 * Millisecond));
            Assert.That(third, Is.EqualTo(207 * Millisecond));
            Assert.That(waits, Is.EqualTo(new[] { TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100) }));
        });
    }

    [Test]
    public void ABatchThatIsLateIsGrantedWithoutAWaitSoTheScheduleCatchesUp()
    {
        using var stop = new NetTestStop();
        var clock = new FakeClock();
        var waited = false;
        var limiter = new NetTestLimiter(
            1000,
            100,
            stop,
            clock,
            _ =>
            {
                waited = true;
                return false;
            });

        limiter.Acquire();
        clock.Now = 450 * Millisecond;
        var due = new[] { limiter.Acquire(), limiter.Acquire(), limiter.Acquire(), limiter.Acquire() };
        Assert.Multiple(() =>
        {
            // The batches 1 to 4 are due at 100 to 400 ms, all in the past: no wait, and each one's due time is its
            // own, so that the slip is measured against the schedule and not against the last grant.
            Assert.That(
                due,
                Is.EqualTo(new long?[] { 100 * Millisecond, 200 * Millisecond, 300 * Millisecond, 400 * Millisecond }));
            Assert.That(waited, Is.False);
        });
    }

    [Test]
    public void AWaitIsInWholeMillisecondsRoundedUp()
    {
        using var stop = new NetTestStop();
        var clock = new FakeClock();
        TimeSpan? seen = null;
        var limiter = new NetTestLimiter(
            1000,
            1,
            stop,
            clock,
            wait =>
            {
                seen ??= wait;
                clock.Now += (long)(wait.TotalMilliseconds * Millisecond);
                return false;
            });

        limiter.Acquire();
        clock.Now += 1;

        // The second batch is due at 1 ms; 1 ns after the start 999_999 ns are left, which is one millisecond.
        limiter.Acquire();
        Assert.That(seen, Is.EqualTo(TimeSpan.FromMilliseconds(1)));
    }

    [Test]
    public void AStopDuringTheWaitEndsTheAcquire()
    {
        using var stop = new NetTestStop();
        var limiter = new NetTestLimiter(1000, 100, stop, new FakeClock(), _ => true);
        Assert.Multiple(() =>
        {
            Assert.That(limiter.Acquire(), Is.Not.Null);
            Assert.That(limiter.Acquire(), Is.Null);
        });
    }

    [Test]
    public void AStopBeforeTheAcquireEndsItAtOnce()
    {
        using var stop = new NetTestStop();
        stop.Request();
        var limiter = new NetTestLimiter(1000, 100, stop, new FakeClock());
        Assert.That(limiter.Acquire(), Is.Null);
    }

    [Test]
    public void ARateOrABatchBelowOneIsRefused()
    {
        using var stop = new NetTestStop();
        Assert.Multiple(() =>
        {
            Assert.That(
                () => new NetTestLimiter(0, 100, stop, new FakeClock()),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new NetTestLimiter(100, 0, stop, new FakeClock()),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    private sealed class FakeClock : INetTestClock
    {
        public long Now { get; set; }

        public long UtcNanos() =>
            Now;

        public long MonotonicNanos() =>
            Now;
    }
}

#endif
