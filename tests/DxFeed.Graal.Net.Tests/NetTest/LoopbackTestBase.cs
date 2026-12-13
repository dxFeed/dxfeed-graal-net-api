// <copyright file="LoopbackTestBase.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Text.Json;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// The shared part of the loopback tests: runs the producer and the consumer of the tool in this process over a
/// loopback connection, and checks their lines, their summaries and the totals.
/// </summary>
public abstract class LoopbackTestBase
{
    /// <summary>
    /// The number of symbols of the producer and of the consumer.
    /// </summary>
    protected const int Symbols = 100;

    protected static readonly JsonElement Schema = NetTestKit.Json("nettest-summary.schema.json");
    protected static readonly JsonElement Regexes = NetTestKit.Json("regexes.json").GetProperty("regexes");

    private string _directory = string.Empty;

    /// <summary>
    /// Gets the temporary directory of the test.
    /// </summary>
    protected string WorkDirectory =>
        _directory;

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

    protected static NetTestSettings Settings(params string[] args)
    {
        var result = new NetTestParser(SummaryPath.CanWrite).Parse(args);
        Assert.That(result, Is.TypeOf<NetTestRunRequest>(), result.ToString());
        return ((NetTestRunRequest)result).Settings;
    }

    protected Outcome Run(params string[] args) =>
        Run(null, args);

    protected Outcome Run(NetTestRunHooks? hooks, params string[] args)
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

    /// <summary>
    /// Runs a producer and a consumer against each other and checks that the totals match and the summaries are valid.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <param name="consumerExtra">More arguments of the consumer.</param>
    /// <param name="producerExtra">More arguments of the producer.</param>
    /// <returns>The outcomes of the producer and of the consumer.</returns>
    protected (Outcome Produced, Outcome Consumer) AssertLoopback(
        string eventType,
        string[] consumerExtra,
        string[]? producerExtra = null)
    {
        var at = Array.IndexOf(consumerExtra, "-C");
        var consumers = at >= 0 ? int.Parse(consumerExtra[at + 1], System.Globalization.CultureInfo.InvariantCulture) : 1;
        var type = eventType switch
        {
            "Trade" => typeof(Trade),
            "Quote" => typeof(Quote),
            "TimeAndSale" => typeof(TimeAndSale),
            _ => throw new ArgumentOutOfRangeException(nameof(eventType), eventType, "not an event type of NetTest"),
        };
        var symbols = Symbols.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Outcome produced;
        Task<Outcome>? consumerTask = null;
        var connectMs = 0L;
        for (var attempt = 1; ; ++attempt)
        {
            var port = TestNetwork.GetFreePort();
            var producerArgs = new[] { "p", ":" + port, "-S", symbols, "-r", "*/1k", "--batch", "10", "--duration", "3s", "-s", "1s", "-n", "prod", "--warmup", "1s", "--event", eventType }
                .Concat(producerExtra ?? Array.Empty<string>()).ToArray();
            var consumerArgs = new[] { "c", "127.0.0.1:" + port, "-S", symbols, "--duration", "6s", "-s", "1s", "-n", "cons", "--warmup", "1s", "--event", eventType }
                .Concat(consumerExtra).ToArray();

            // The producer publishes only what is subscribed, so the consumer starts once the sockets are bound, and
            // the first batch waits until it is connected and its subscription has arrived at the producer.
            //
            // Each side counts its duration from its own start: the consumer from its connect call, the producer from
            // its first batch. The consumer has to outlive the producer and receive its last records, so it runs 3 s
            // longer than the producer publishes: the time goes to the connection, the subscription and the last
            // records (with 1.3 s, a stall of the connection or of the delivery in a loaded full run could cut the
            // last ones off).
            var hooks = new NetTestRunHooks
            {
                BeforeGenerators = endpoints =>
                {
                    var connecting = System.Diagnostics.Stopwatch.StartNew();
                    consumerTask = Task.Run(() => Run(consumerArgs));
                    TestWait.Until(
                        () => endpoints.Sum(e => e.GetConnectors().Sum(c => c.ConnectionCount)) >= consumers,
                        "the consumer connected");
                    connectMs = connecting.ElapsedMilliseconds;
                    AwaitSubscription(endpoints, type);
                },
            };
            produced = Run(hooks, producerArgs);

            // The port is chosen before the producer binds it, so another process can take it in between: then the
            // producer fails before it starts the consumer, and the run is repeated with another port.
            if (consumerTask != null || attempt == 3 || !produced.Stderr.Contains("is the port already in use?"))
            {
                break;
            }
        }

        Assert.That(consumerTask, Is.Not.Null, "the producer started the consumer: " + produced.Stderr);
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
            Assert.That(received, Is.EqualTo(sent), $"no loss (the consumer connected in {connectMs} ms)");
            Assert.That(
                consumer.Summary!.Value.GetProperty("symbols_seen").GetInt64(),
                Is.EqualTo(Symbols),
                "every symbol arrived");
            Assert.That(consumer.Summary!.Value.GetProperty("e2e_lag").GetProperty("count").GetInt64(), Is.GreaterThan(0));
            Assert.That(produced.Summary!.Value.GetProperty("publish_call").GetProperty("calls").GetInt64(), Is.GreaterThan(0));
        });

        return (produced, consumer);
    }

    protected static void AssertLines(string stdout, string side)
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

    protected sealed record Outcome(int Exit, string Stdout, string Stderr, JsonElement? Summary);

    /// <summary>
    /// Waits until the subscriptions of the consumers have arrived at the producer: the publisher subscriptions of its
    /// endpoints hold every symbol together.
    /// </summary>
    private static void AwaitSubscription(IReadOnlyList<DXEndpoint> endpoints, Type type)
    {
        var subscribed = new HashSet<string>();
        EventHandler<SymbolsChangedEventArgs> added = (_, e) =>
        {
            lock (subscribed)
            {
                subscribed.UnionWith(e.Symbols.Select(s => s.ToString() ?? string.Empty));
            }
        };
        var subscriptions = endpoints.Select(e => e.GetPublisher().GetSubscription(type)).ToList();
        subscriptions.ForEach(s => s.SymbolsAdded += added);
        try
        {
            TestWait.Until(
                () =>
                {
                    lock (subscribed)
                    {
                        return subscribed.Count >= Symbols;
                    }
                },
                "the subscription of the consumer arrived at the producer");
        }
        finally
        {
            subscriptions.ForEach(s => s.SymbolsAdded -= added);
        }
    }
}

#endif
