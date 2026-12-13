// <copyright file="LoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Text.Json;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs the producer and the consumer of the tool in this process, over a loopback connection, and checks their
/// lines, their summaries and the exit codes. The runs are real: a publisher and a feed of the library talk over TCP.
/// </summary>
[TestFixture]
public class LoopbackTest : LoopbackTestBase
{
    /// <summary>
    /// The time to wait for a statistics sample that must not come: longer than two sampling periods of 1 s.
    /// </summary>
    private static readonly TimeSpan QuietAfterTheRun = TimeSpan.FromMilliseconds(2500);

    [Test]
    public void TradesGoFromTheProducerToTheConsumerWithoutLoss() =>
        AssertLoopback("Trade", Array.Empty<string>());

    [Test]
    public void TimeAndSalesGoFromTheProducerToTheConsumerWithoutLoss() =>
        AssertLoopback("TimeAndSale", Array.Empty<string>());

    [Test]
    public void TwoConsumerInstancesShareTheSymbolsAndLoseNothing() =>
        AssertLoopback("Trade", new[] { "-C", "2" });

    [Test]
    public void TheDurationEndsTheRunWithTheExitCode0AndTheStatusOk()
    {
        var run = Run("p", ":" + TestNetwork.GetFreePort(), "-S", "50", "-r", "*/1k", "--duration", "1500ms", "-s", "1s");
        Assert.Multiple(() =>
        {
            Assert.That(run.Exit, Is.EqualTo(0), run.Stderr);
            Assert.That(run.Summary!.Value.GetProperty("status").GetString(), Is.EqualTo("ok"));
            Assert.That(run.Summary!.Value.GetProperty("exit_code").GetInt32(), Is.EqualTo(0));
        });
    }

    [Test]
    public void AStopRequestEndsTheRunLikeTheDurationWithTheStatusStoppedBySignal()
    {
        var settings = Settings(
            "p",
            ":" + TestNetwork.GetFreePort(),
            "-S",
            "50",
            "-r",
            "*/1k",
            "-s",
            "1s",
            "--summary",
            Path.Combine(WorkDirectory, "stopped.json"));
        using var stop = new NetTestStop();
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var samples = 0;
        var hooks = new NetTestRunHooks { OnSample = _ => Interlocked.Increment(ref samples) };
        var task = Task.Run(() => NetTestRun.Execute(settings, stop, stdout, stderr, NetTestClock.Instance, hooks));

        // The statistics thread takes its first sample at the start and the next one a period later: the run is
        // under way.
        TestWait.Until(() => Volatile.Read(ref samples) >= 2, "the second statistics sample");
        stop.RequestBySignal();
        Assert.That(task.Wait(TimeSpan.FromSeconds(30)), Is.True);
        using var summary = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(WorkDirectory, "stopped.json")));
        Assert.Multiple(() =>
        {
            Assert.That(task.Result, Is.EqualTo(0), stderr.ToString());
            Assert.That(summary.RootElement.GetProperty("status").GetString(), Is.EqualTo("stopped_by_signal"));
        });
    }

    [Test]
    public void ConnectionsWithoutRecordsEndTheConsumerWithTheStatusNoData()
    {
        var port = TestNetwork.GetFreePort();

        // A live publisher that publishes nothing: the consumer is connected, and no record comes.
        using var publisher = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.Publisher).Build();
        publisher.Connect(":" + port);
        var hooks = new NetTestRunHooks
        {
            Watchdog = new NetTestWatchdogTimeouts(TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(1500)),
        };
        var run = Run(hooks, "c", "127.0.0.1:" + port, "-S", "10", "-s", "1s", "--duration", "60s");
        Assert.Multiple(() =>
        {
            Assert.That(run.Exit, Is.EqualTo(1));
            Assert.That(run.Stderr, Does.Contain("NetTest: no_data: no records for 1500 ms after the connection"));
            Assert.That(run.Summary!.Value.GetProperty("status").GetString(), Is.EqualTo("no_data"));
            Assert.That(JsonSchemaValidator.Validate(Schema, run.Summary!.Value), Is.Empty);
        });
    }

    [Test]
    public void ACollectorThatCannotBindItsPortIsAFailureOfTheRun()
    {
        var port = TestNetwork.GetFreePort();
        using var occupied = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.Publisher).Build();
        occupied.Connect(":" + port);
        var run = Run("p", ":" + port, "-S", "10", "--duration", "5s");
        Assert.Multiple(() =>
        {
            Assert.That(run.Exit, Is.EqualTo(1));
            Assert.That(run.Stderr, Does.Contain("NetTest: the server socket"));
            Assert.That(run.Summary!.Value.GetProperty("status").GetString(), Is.EqualTo("error"));
        });
    }

    [Test]
    public void AnAddressTheEndpointRejectsEndsTheRunWithItsStatisticsThread()
    {
        // The consumer connects after its statistics thread has started; the failure must stop that thread too.
        var returned = 0;
        var late = 0;
        var hooks = new NetTestRunHooks
        {
            OnSample = _ =>
            {
                if (Volatile.Read(ref returned) != 0)
                {
                    Interlocked.Increment(ref late);
                }
            },
        };
        var run = Run(hooks, "c", "127.0.0.1:notaport", "-S", "10", "-s", "1s", "--duration", "60s");
        Volatile.Write(ref returned, 1);

        // No sentinel shows that a thread is gone.
        Thread.Sleep(QuietAfterTheRun);
        Assert.Multiple(() =>
        {
            Assert.That(run.Exit, Is.EqualTo(1), run.Stderr);
            Assert.That(run.Summary!.Value.GetProperty("status").GetString(), Is.EqualTo("error"));
            Assert.That(Volatile.Read(ref late), Is.Zero, "statistics samples after the end of the run");
        });
    }

    [TestCase("127.0.0.1:{0}[login=entitle:SECRETTOKEN42]", "127.0.0.1:{0}[login=entitle:***]")]
    [TestCase("alice:SECRETPASS43@127.0.0.1:{0}", "alice:***@127.0.0.1:{0}")]
    public void TheCredentialsOfTheAddressStayOutOfTheSummaryAndTheMessages(string address, string masked)
    {
        // Nothing listens on the port, so the login is never sent; the endpoint rejects the second address with an
        // exception that quotes the user information.
        var port = TestNetwork.GetFreePort();
        var run = Run(
            "c",
            string.Format(System.Globalization.CultureInfo.InvariantCulture, address, port),
            "-S",
            "10",
            "-s",
            "1s",
            "--duration",
            "3s");
        var summary = run.Summary!.Value;
        Assert.Multiple(() =>
        {
            Assert.That(run.Stderr, Does.Not.Contain("SECRET"));
            Assert.That(run.Stdout, Does.Not.Contain("SECRET"));
            Assert.That(summary.GetRawText(), Does.Not.Contain("SECRET"));
            Assert.That(
                summary.GetProperty("config").GetProperty("address").GetString(),
                Is.EqualTo(string.Format(System.Globalization.CultureInfo.InvariantCulture, masked, port)));
            Assert.That(JsonSchemaValidator.Validate(Schema, summary), Is.Empty);
        });
    }

    [Test]
    public void AFailedConnectorSnapshotKeepsThePreviousCountOfConnectionsAndHasNoConnectors()
    {
        var port = TestNetwork.GetFreePort();
        using var server = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.Publisher).Build();
        using var client = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.Feed).Build();
        server.Connect(":" + port);
        client.Connect("127.0.0.1:" + port);
        TestWait.Until(() => server.GetConnectors().Sum(c => c.ConnectionCount) >= 1, "a connection");

        var fail = false;
        var sampler = new NetTestSampler(
            new[] { server },
            new[] { new NetTestInstanceCounters() },
            endpoint => fail ? throw new InvalidOperationException("the snapshot failed") : endpoint.GetConnectors(),
            () => throw new InvalidOperationException("no runtime"));
        var good = sampler.Take();
        fail = true;
        var bad = sampler.Take();
        Assert.Multiple(() =>
        {
            Assert.That(good.Connections, Is.EqualTo(1));
            Assert.That(good.Connectors, Has.Count.EqualTo(1));
            Assert.That(bad.Connections, Is.EqualTo(1));
            Assert.That(bad.Connectors, Is.Null);
            Assert.That(sampler.Connections, Is.EqualTo(1));
            Assert.That(bad.Runtime, Is.EqualTo(default(NetTestRuntimeSample)));
        });
        var lines = NetTestLines.RuntimeLine("x", 1_000_000_000, good.Runtime, bad.Runtime);
        Assert.That(lines, Does.Contain("heap n/a of n/a, gc n/a, cpu n/a"));
    }
}

#endif
