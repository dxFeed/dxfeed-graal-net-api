// <copyright file="PollLoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Diagnostics;
using System.Text.Json;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs the consumer of the tool with <c>--delivery poll</c> and the producer with <c>--legacy</c> in this process,
/// over a loopback connection.
/// </summary>
[TestFixture]
public class PollLoopbackTest : LoopbackTestBase
{
    [Test]
    public void PolledTradesGoWithoutLoss()
    {
        var (_, consumer) = AssertLoopback("Trade", new[] { "--delivery", "poll" });
        Assert.That(Config(consumer).GetProperty("delivery").GetString(), Is.EqualTo("poll"));
    }

    [Test]
    public void PolledTimeAndSalesAndQuotesGoWithoutLossToTwoInstances()
    {
        foreach (var type in new[] { "TimeAndSale", "Quote" })
        {
            var (_, consumer) = AssertLoopback(type, new[] { "--delivery", "poll", "-C", "2" });
            Assert.That(Config(consumer).GetProperty("delivery").GetString(), Is.EqualTo("poll"), type);
        }
    }

    [Test]
    public void TheListenerIsTheDefaultDeliveryAndThePublisherHasNone()
    {
        var (produced, consumer) = AssertLoopback("Trade", Array.Empty<string>());
        Assert.Multiple(() =>
        {
            Assert.That(Config(consumer).GetProperty("delivery").GetString(), Is.EqualTo("listener"));
            Assert.That(Config(produced).GetProperty("delivery").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void AStopDuringAnIdlePollEndsTheRunQuickly()
    {
        // A consumer without a peer polls an empty queue.
        var settings = Settings(
            "c",
            "127.0.0.1:" + TestNetwork.GetFreePort(),
            "-S",
            "10",
            "--delivery",
            "poll",
            "-s",
            "1s",
            "--duration",
            "60s");
        using var stop = new NetTestStop();
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var samples = 0;
        var hooks = new NetTestRunHooks { OnSample = _ => Interlocked.Increment(ref samples) };
        var task = Task.Run(() => NetTestRun.Execute(settings, stop, stdout, stderr, NetTestClock.Instance, hooks));

        // The pollers are idle after a few polls of 100 ms. The statistics thread takes its first sample at the start
        // and the next ones at the whole seconds of the clock: the third sample comes at least 1 s after the start.
        TestWait.Until(() => Volatile.Read(ref samples) >= 3, "the third statistics sample");
        var watch = Stopwatch.StartNew();
        stop.RequestBySignal();
        Assert.That(task.Wait(TimeSpan.FromSeconds(30)), Is.True, "the run did not end");
        watch.Stop();
        Assert.Multiple(() =>
        {
            Assert.That(task.Result, Is.EqualTo(0), stderr.ToString());
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)), "the end of the run after the stop");
        });
    }

    [Test]
    public void TheLegacyPublishingGivesTheSameTotalsAsTheCurrentOne()
    {
        var (produced, consumer) = AssertLoopback("Trade", Array.Empty<string>(), new[] { "--legacy" });
        Assert.Multiple(() =>
        {
            Assert.That(produced.Summary!.Value.GetProperty("records").GetInt64(), Is.GreaterThan(1000));
            Assert.That(
                consumer.Summary!.Value.GetProperty("records").GetInt64(),
                Is.EqualTo(produced.Summary!.Value.GetProperty("records").GetInt64()));
        });
    }

    private static JsonElement Config(Outcome run) =>
        run.Summary!.Value.GetProperty("config");
}

#endif
