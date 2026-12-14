// <copyright file="TestWait.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;

namespace DxFeed.Graal.Net.Tests;

/// <summary>
/// Waits of the tests for a condition, instead of fixed sleeps: the test goes on as soon as the condition holds, and
/// the generous deadline costs time only when the test fails.
/// </summary>
internal static class TestWait
{
    /// <summary>
    /// The default deadline: long enough for a loaded CI machine.
    /// </summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// Waits until the condition holds, polling it; fails the test when the deadline passes first.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="what">What the test waits for, for the message of the failure.</param>
    /// <param name="deadline">The deadline; <see cref="Deadline"/> when <c>null</c>.</param>
    public static void Until(Func<bool> condition, string what, TimeSpan? deadline = null)
    {
        var limit = deadline ?? Deadline;
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > limit)
            {
                Assert.Fail($"{what}: not within {limit.TotalSeconds} s");
            }

            Thread.Sleep(PollInterval);
        }
    }
}
