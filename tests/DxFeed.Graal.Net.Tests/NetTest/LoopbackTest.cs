// <copyright file="LoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Text.Json;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs the producer and the consumer of the tool in this process, over a loopback connection, and checks their
/// lines, their summaries and the exit codes. The runs are real: a publisher and a feed of the library talk over TCP.
/// </summary>
[TestFixture]
public class LoopbackTest
{
    private static readonly JsonElement Schema = NetTestKit.Json("nettest-summary.schema.json");
    private static readonly JsonElement Regexes = NetTestKit.Json("regexes.json").GetProperty("regexes");

    private string _directory = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "nettest-loopback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_directory, true);
        }
        catch (IOException)
        {
            // A leftover of a test in the temporary directory.
        }
    }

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
            Path.Combine(_directory, "stopped.json"));
        using var stop = new NetTestStop();
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var task = Task.Run(() => NetTestRun.Execute(settings, stop, stdout, stderr, NetTestClock.Instance));
        Thread.Sleep(1500);
        stop.RequestBySignal();
        Assert.That(task.Wait(TimeSpan.FromSeconds(30)), Is.True);
        using var summary = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_directory, "stopped.json")));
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
        Thread.Sleep(2500);
        Assert.Multiple(() =>
        {
            Assert.That(run.Exit, Is.EqualTo(1), run.Stderr);
            Assert.That(run.Summary!.Value.GetProperty("status").GetString(), Is.EqualTo("error"));
            Assert.That(Volatile.Read(ref late), Is.Zero, "statistics samples after the end of the run");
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
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (server.GetConnectors().Sum(c => c.ConnectionCount) < 1)
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(deadline), "no connection");
            Thread.Sleep(20);
        }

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

    private static NetTestSettings Settings(params string[] args)
    {
        var result = new NetTestParser(SummaryPath.CanWrite).Parse(args);
        Assert.That(result, Is.TypeOf<NetTestRunRequest>(), result.ToString());
        return ((NetTestRunRequest)result).Settings;
    }

    private Outcome Run(params string[] args) =>
        Run(null, args);

    private Outcome Run(NetTestRunHooks? hooks, params string[] args)
    {
        var summary = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".json");
        var settings = Settings(args.Concat(new[] { "--summary", summary }).ToArray());
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        using var stop = new NetTestStop();
        var exit = NetTestRun.Execute(settings, stop, stdout, stderr, NetTestClock.Instance, hooks);
        JsonElement? document = null;
        if (File.Exists(summary))
        {
            document = JsonDocument.Parse(File.ReadAllBytes(summary)).RootElement;
        }

        return new Outcome(exit, stdout.ToString(), stderr.ToString(), document);
    }

    private void AssertLoopback(string eventType, string[] extra)
    {
        var port = TestNetwork.GetFreePort();
        var producerArgs = new[] { "p", ":" + port, "-S", "100", "-r", "*/1k", "--batch", "10", "--duration", "4s", "-s", "1s", "-n", "prod", "--warmup", "1s", "--event", eventType };
        var consumerArgs = new[] { "c", "127.0.0.1:" + port, "-S", "100", "--duration", "6s", "-s", "1s", "-n", "cons", "--warmup", "1s", "--event", eventType }
            .Concat(extra).ToArray();
        var consumers = int.Parse(extra.Length > 1 ? extra[1] : "1", System.Globalization.CultureInfo.InvariantCulture);
        Task<Outcome>? consumerTask = null;

        // The producer publishes only what is subscribed, so the consumer starts once the sockets are bound, and the
        // first batch waits until it is connected and its subscription has had time to arrive.
        var hooks = new NetTestRunHooks
        {
            BeforeGenerators = endpoints =>
            {
                consumerTask = Task.Run(() => Run(consumerArgs));
                var deadline = DateTime.UtcNow.AddSeconds(30);
                while (endpoints.Sum(e => e.GetConnectors().Sum(c => c.ConnectionCount)) < consumers)
                {
                    Assert.That(DateTime.UtcNow, Is.LessThan(deadline), "the consumer did not connect");
                    Thread.Sleep(20);
                }

                Thread.Sleep(700);
            },
        };
        var produced = Run(hooks, producerArgs);
        Assert.That(consumerTask!.Wait(TimeSpan.FromSeconds(60)), Is.True);
        var consumer = consumerTask.Result;
        Assert.Multiple(() =>
        {
            Assert.That(produced.Exit, Is.EqualTo(0), produced.Stderr);
            Assert.That(consumer.Exit, Is.EqualTo(0), consumer.Stderr);
            Assert.That(produced.Stderr, Is.Empty);
            Assert.That(consumer.Stderr, Is.Empty);
            foreach (var (run, side) in new[] { (produced, "Producer"), (consumer, "Consumer") })
            {
                AssertLines(run.Stdout, side);
                Assert.That(
                    JsonSchemaValidator.Validate(Schema, run.Summary!.Value),
                    Is.Empty,
                    side + " summary against the schema");
                Assert.That(run.Summary!.Value.GetProperty("status").GetString(), Is.EqualTo("ok"), side);
            }

            var sent = produced.Summary!.Value.GetProperty("records").GetInt64();
            var received = consumer.Summary!.Value.GetProperty("records").GetInt64();
            Assert.That(sent, Is.GreaterThan(1000), "the producer published");
            Assert.That(received, Is.EqualTo(sent), "no loss");
            Assert.That(
                consumer.Summary!.Value.GetProperty("symbols_seen").GetInt64(),
                Is.EqualTo(100),
                "every symbol arrived");
            Assert.That(consumer.Summary!.Value.GetProperty("e2e_lag").GetProperty("count").GetInt64(), Is.GreaterThan(0));
            Assert.That(produced.Summary!.Value.GetProperty("publish_call").GetProperty("calls").GetInt64(), Is.GreaterThan(0));
        });
    }

    private static void AssertLines(string stdout, string side)
    {
        var summary = new Regex(Regexes.GetProperty("summary").GetString()!, RegexOptions.CultureInvariant);
        var instance = new Regex(Regexes.GetProperty("instance").GetString()!, RegexOptions.CultureInvariant);
        var runtime = new Regex(Regexes.GetProperty("runtime").GetString()!, RegexOptions.CultureInvariant);
        var lines = stdout.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToList();
        Assert.Multiple(() =>
        {
            foreach (var line in lines)
            {
                Assert.That(
                    summary.IsMatch(line) || instance.IsMatch(line) || runtime.IsMatch(line),
                    Is.True,
                    $"{side}: {line}");
            }

            var summaries = lines.Where(l => summary.IsMatch(l)).ToList();
            Assert.That(summaries, Is.Not.Empty, side + " printed a statistics block");
            Assert.That(summaries[0], Does.Contain("NetTest" + side + "Side-"));
            Assert.That(lines.Count(l => runtime.IsMatch(l)), Is.EqualTo(summaries.Count), "one runtime line per block");
        });
    }

    private sealed record Outcome(int Exit, string Stdout, string Stderr, JsonElement? Summary);
}

#endif
