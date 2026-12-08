// <copyright file="CreatingThreadDetach.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Reflection;

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// The first call of the process runs on a started thread, which creates the isolate, and the thread then ends.
/// The isolate is created once per process, so the scenario runs in this child process. It prints whether the thread
/// exit callback was enabled for the creating thread (<c>creatorDetachRegistered</c>) and for a later thread
/// (<c>laterDetachRegistered</c>), and the thread counts of the isolate. It exits with 0 when the creating thread
/// detached: the callback was enabled for it, and the thread count of the isolate came back to the count it had while
/// the creating thread was alive, less that thread, plus the threads started or attached since (the main thread and
/// any thread of the isolate itself).
/// </summary>
internal static class CreatingThreadDetach
{
    /// <summary>
    /// The first argument of the command line that selects this scenario.
    /// </summary>
    public const string Option = "--creating-thread-detach";

    private const int NotDetached = 6;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Runs the scenario.
    /// </summary>
    /// <returns>The exit code: 0 when the creating thread detached, 6 when it did not.</returns>
    public static int Run()
    {
        var creatorRegistered = false;
        RuntimeStatistics? withCreator = null;
        Exception? error = null;
        var creator = new Thread(() =>
        {
            try
            {
                _ = SdkVersion.Get();
                creatorRegistered = IsDetachRegistered();
                withCreator = RuntimeStatistics.Get();
            }
            catch (Exception e)
            {
                error = e;
            }
        });
        creator.Start();
        creator.Join();
        if (error != null)
        {
            throw new InvalidOperationException("The creating thread failed", error);
        }

        // The main thread attaches here, which counts as a started thread.
        _ = SdkVersion.Get();
        var laterRegistered = IsDetachRegistered();
        var after = RuntimeStatistics.Get();
        var stopwatch = Stopwatch.StartNew();
        while (!Detached(withCreator!, after) && stopwatch.Elapsed < Timeout)
        {
            Thread.Sleep(100);
            after = RuntimeStatistics.Get();
        }

        Console.WriteLine($"creatorDetachRegistered={creatorRegistered}");
        Console.WriteLine($"laterDetachRegistered={laterRegistered}");
        Console.WriteLine($"threadCountWithCreator={withCreator!.ThreadCount}");
        Console.WriteLine($"startedWithCreator={withCreator.TotalStartedThreadCount}");
        Console.WriteLine($"threadCountAfterCreator={after.ThreadCount}");
        Console.WriteLine($"startedAfterCreator={after.TotalStartedThreadCount}");
        return creatorRegistered && Detached(withCreator, after) ? 0 : NotDetached;
    }

    /// <summary>
    /// Whether the thread count tells that the creating thread has detached: the count is at most the count with the
    /// creating thread, less that thread, plus the threads started or attached since. A creating thread that stays
    /// attached keeps the count one above it, unless a thread of the isolate has ended meanwhile.
    /// </summary>
    private static bool Detached(RuntimeStatistics withCreator, RuntimeStatistics after) =>
        after.ThreadCount <=
        withCreator.ThreadCount - 1 + (after.TotalStartedThreadCount - withCreator.TotalStartedThreadCount);

    /// <summary>
    /// Whether the thread exit callback that detaches the current thread is enabled, through the internal
    /// <c>IsolateThread.IsDetachOnThreadExitEnabledForCurrentThread</c>: the library does not expose its internals
    /// to this program.
    /// </summary>
    private static bool IsDetachRegistered()
    {
        var isolateThread = typeof(SdkVersion).Assembly.GetType("DxFeed.Graal.Net.Native.Graal.IsolateThread", true)!;
        var method = isolateThread.GetMethod(
            "IsDetachOnThreadExitEnabledForCurrentThread",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        return (bool)method.Invoke(null, null)!;
    }
}
