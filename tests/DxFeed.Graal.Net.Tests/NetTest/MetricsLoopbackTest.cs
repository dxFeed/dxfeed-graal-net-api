// <copyright file="MetricsLoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Text;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs the tool in this process with <c>--metrics-port</c>, reads the port from the metrics line and scrapes
/// <c>/metrics</c> while the run is on.
/// </summary>
[TestFixture]
public class MetricsLoopbackTest : LoopbackTestBase
{
    private static readonly Regex MetricsLine = new(@"\{\*NetTestMetrics-(\S+)\*\} http://(\S+):(\d+)/metrics", RegexOptions.Compiled);
    private static readonly Regex TypeLine = new(@"^# TYPE (\S+) (\S+)$", RegexOptions.Compiled | RegexOptions.Multiline);

    [Test]
    public void TheProducerServesTheMetricsOfTheKitSample() =>
        AssertScrape(
            "p",
            "metrics-sample-producer.txt",
            port => new[] { "p", ":" + port, "-S", "20", "-r", "*/1k", "--batch", "10" });

    [Test]
    public void TheConsumerServesTheMetricsOfTheKitSample()
    {
        var port = TestNetwork.GetFreePort();

        // A live publisher with nothing to publish: the consumer connects, and its metrics need no records.
        var publisher = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.Publisher).Build();
        try
        {
            publisher.Connect(":" + port);
            AssertScrape(
                "c",
                "metrics-sample-consumer.txt",
                _ => new[] { "c", "127.0.0.1:" + port, "-S", "20" });
        }
        finally
        {
            publisher.CloseAndAwaitTermination();
        }
    }

    private static Dictionary<string, string> Types(string text) =>
        TypeLine.Matches(text).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

    private static void AssertScrape(
        string mode,
        string kitFile,
        Func<int, string[]> arguments)
    {
        var kit = Types(NetTestKit.Text(kitFile));
        var settings = Settings(
            arguments(TestNetwork.GetFreePort())
                .Concat(new[] { "--metrics-port", "127.0.0.1:0", "-s", "1s", "--duration", "60s" })
                .ToArray());
        var stdout = new LockedWriter();
        var stderr = new LockedWriter();
        using var stop = new NetTestStop();
        var task = Task.Run(() => NetTestRun.Execute(settings, stop, stdout, stderr, NetTestClock.Instance));
        try
        {
            var port = ReadPort(stdout, task, mode);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var deadline = DateTime.UtcNow.AddSeconds(30);
            Dictionary<string, string> scraped;
            string contentType;
            System.Net.HttpStatusCode status;
            do
            {
                using var response = client.GetAsync($"http://127.0.0.1:{port}/metrics").GetAwaiter().GetResult();
                status = response.StatusCode;
                contentType = string.Join(",", response.Content.Headers.NonValidated["Content-Type"]);
                scraped = Types(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());

                // The connector statistics v2 come with the first snapshot of the statistics thread.
                if (kit.Keys.All(scraped.ContainsKey) || DateTime.UtcNow > deadline)
                {
                    break;
                }

                Thread.Sleep(250);
            }
            while (true);

            Assert.Multiple(() =>
            {
                Assert.That((int)status, Is.EqualTo(200));
                Assert.That(contentType, Is.EqualTo("text/plain; version=0.0.4; charset=utf-8"));
                foreach (var (name, type) in kit)
                {
                    Assert.That(scraped, Does.ContainKey(name), "TYPE line of " + name);
                    Assert.That(scraped.GetValueOrDefault(name), Is.EqualTo(type), "type of " + name);
                }
            });
        }
        finally
        {
            stop.RequestBySignal();
            Assert.That(task.Wait(TimeSpan.FromSeconds(60)), Is.True, "the run ended");
        }

        Assert.That(task.Result, Is.EqualTo(0), stderr.ToString());
    }

    private static int ReadPort(LockedWriter stdout, Task<int> run, string mode)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < deadline)
        {
            if (MetricsLine.Match(stdout.ToString()) is { Success: true } match)
            {
                Assert.That(match.Groups[2].Value, Is.EqualTo("127.0.0.1"), mode);
                return int.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
            }

            Assert.That(run.IsCompleted, Is.False, "the run ended before the metrics line: " + stdout);
            Thread.Sleep(50);
        }

        Assert.Fail("no metrics line: " + stdout);
        return 0;
    }

    /// <summary>
    /// A writer that a test reads while the run writes to it.
    /// </summary>
    private sealed class LockedWriter : TextWriter
    {
        private readonly object _lock = new();
        private readonly StringBuilder _text = new();

        public override Encoding Encoding =>
            Encoding.UTF8;

        public override void Write(char value)
        {
            lock (_lock)
            {
                _text.Append(value);
            }
        }

        public override void Write(string? value)
        {
            lock (_lock)
            {
                _text.Append(value);
            }
        }

        public override string ToString()
        {
            lock (_lock)
            {
                return _text.ToString();
            }
        }
    }
}

#endif
