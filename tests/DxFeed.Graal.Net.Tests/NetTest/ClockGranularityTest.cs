// <copyright file="ClockGranularityTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Probes the granularity of <c>DateTime.UtcNow</c>, which NetTest uses for the event time and the receive time. A
/// clock that steps coarser than a millisecond would make every lag a multiple of that step and every batch of a
/// run share one time, so the tool would have to fall back to a wall clock plus a monotonic clock.
/// </summary>
[TestFixture]
public class ClockGranularityTest
{
    private const int Reads = 1_000_000;
    private const long MillisecondTicks = TimeSpan.TicksPerMillisecond;

    [Test]
    public void TheWallClockStepsFinerThanAMillisecond()
    {
        long previous = DateTime.UtcNow.Ticks;
        long smallestStep = long.MaxValue;
        long largestStep = 0;
        var distinct = 1;
        for (var i = 0; i < Reads; i++)
        {
            var now = DateTime.UtcNow.Ticks;
            if (now == previous)
            {
                continue;
            }

            distinct++;
            var step = now - previous;
            smallestStep = Math.Min(smallestStep, Math.Abs(step));
            largestStep = Math.Max(largestStep, Math.Abs(step));
            previous = now;
        }

        // A tick is 100 ns.
        var report = $"DateTime.UtcNow: {distinct} distinct values in {Reads} reads, smallest step " +
                     $"{smallestStep * 100} ns, largest step {largestStep * 100} ns";
        TestContext.Out.WriteLine(report);

        Assert.Multiple(() =>
        {
            Assert.That(distinct, Is.GreaterThan(1), "the clock never moved: " + report);
            Assert.That(smallestStep, Is.LessThanOrEqualTo(MillisecondTicks), "the clock is coarser than 1 ms: " + report);
        });
        Assert.Pass(report);
    }
}

#endif
