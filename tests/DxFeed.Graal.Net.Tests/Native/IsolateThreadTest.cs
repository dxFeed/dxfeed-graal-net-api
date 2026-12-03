// <copyright file="IsolateThreadTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Graal;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks that a managed thread the API attaches to the isolate detaches when it exits,
/// so short-lived threads do not pile up in the thread list of the isolate.
/// </summary>
[TestFixture]
public class IsolateThreadTest
{
    private const int ShortLivedThreads = 2000;
    private const int ThreadsAtOnce = 16;

    // Slack for the threads of the isolate itself, which may start or stop while the test runs.
    private const int ThreadCountSlack = 100;

    [Test]
    public void TheNativeCallbackDetachesOnDotNetCore()
    {
        if (RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal))
        {
            Assert.Ignore(".NET Framework has no NativeLibrary and keeps the managed callback.");
        }

        Assert.Multiple(() =>
        {
            Assert.That(IsolateThread.HasNativeThreadExitCallback, Is.True);
            Assert.That(IsolateThread.DetachesOnThreadExit, Is.True);
        });
    }

    [Test]
    public void ShortLivedThreadsDetachWhenTheyExit()
    {
        _ = SystemProperty.GetProperty("dxfeed.test.isolate.thread");
        var before = RuntimeStatistics.Get().ThreadCount;

        var stopwatch = Stopwatch.StartNew();
        for (var started = 0; started < ShortLivedThreads; started += ThreadsAtOnce)
        {
            var threads = Enumerable.Range(0, ThreadsAtOnce)
                .Select(_ => new Thread(() => SystemProperty.GetProperty("dxfeed.test.isolate.thread")))
                .ToList();
            threads.ForEach(thread => thread.Start());
            threads.ForEach(thread => thread.Join());
        }

        var runtime = RuntimeInformation.FrameworkDescription;
        TestContext.Out.WriteLine($"{ShortLivedThreads} threads on {runtime}: {stopwatch.ElapsedMilliseconds} ms");

        // A thread may still be in its exit callbacks after Join returns (Linux, macOS), so wait for the count.
        Assert.That(
            () => RuntimeStatistics.Get().ThreadCount - before,
            Is.LessThan(ThreadCountSlack).After(10_000, 100));
    }
}
