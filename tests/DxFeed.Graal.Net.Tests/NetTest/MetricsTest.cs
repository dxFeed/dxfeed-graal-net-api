// <copyright file="MetricsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Globalization;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the exposition of the metrics against the scrapes of the kit: the names, the types and the label sets, not
/// the values.
/// </summary>
[TestFixture]
public class MetricsTest
{
    private static readonly Regex SampleLine = new(@"^([a-z0-9_]+)\{([^}]*)\} (\S+)$", RegexOptions.Compiled);

    private static readonly Regex LabelKey = new(@"([a-z_]+)=""", RegexOptions.Compiled);

    private static NetTestMetricsInput Consumer()
    {
        var lags = new NetTestLagInterval();
        foreach (var lag in new long[] { -5, 60_000, 300_000, 700_000, 3_000_000, 2_000_000_000 })
        {
            lags.Record(lag);
        }

        return new NetTestMetricsInput
        {
            Side = NetTestMode.Consumer,
            Name = "bench",
            Version = "1.2.3",
            SdkVersion = "3.20.0",
            Role = "STREAM_FEED",
            Event = "Trade",
            Collector = "stream",
            InstanceRecords = new long[] { 10, 20 },
            InstanceConnections = new[] { 1, 1 },
            Lags = lags,
            Connectors = new NetTestConnectorTotals(100, 20, 30, 4, new NetTestConnectorTotalsV2(1_500_000, 2_500_000, 7)),
            Runtime = new NetTestRuntimeSample(1000, 2000, 3, 380, 365_400_000_000),
        };
    }

    private static NetTestMetricsInput Producer() =>
        new()
        {
            Side = NetTestMode.Producer,
            Name = "bench",
            Version = "1.2.3",
            SdkVersion = "3.20.0",
            Role = "STREAM_PUBLISHER",
            Event = "Trade",
            Collector = "stream",
            InstanceRecords = new long[] { 10, 20 },
            InstanceConnections = new[] { 1, 0 },
            PublishNanos = 86_100_000_000,
            PublishCalls = 2_100_000,
            ScheduleSlipNanos = 12_000,
            Connectors = new NetTestConnectorTotals(100, 20, 30, 4, new NetTestConnectorTotalsV2(1_500_000, 2_500_000, 7)),
            Runtime = new NetTestRuntimeSample(1000, 2000, 3, 380, 365_400_000_000),
        };

    private static List<string> TypeLines(string text) =>
        text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n').Where(l => l.StartsWith("# TYPE ", StringComparison.Ordinal)).ToList();

    private static SortedSet<string> SampleShapes(string text)
    {
        var shapes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var line in text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n').Where(l => l.Length > 0 && l[0] != '#'))
        {
            var match = SampleLine.Match(line);
            Assert.That(match.Success, Is.True, line);
            var keys = LabelKey.Matches(match.Groups[2].Value).Select(m => m.Groups[1].Value);
            shapes.Add(match.Groups[1].Value + "{" + string.Join(",", keys) + "}");
        }

        return shapes;
    }

    private static List<double> Bounds(string text) =>
        Regex.Matches(text, @"_bucket\{[^}]*le=""([^""]+)""\}")
            .Select(m => m.Groups[1].Value == "+Inf" ? double.PositiveInfinity : double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToList();

    [Test]
    public void ConsumerHasTheNamesTypesAndLabelsOfTheKitSample()
    {
        var kit = NetTestKit.Text("metrics-sample-consumer.txt");
        var text = NetTestExposition.Render(Consumer());
        Assert.Multiple(() =>
        {
            Assert.That(TypeLines(text), Is.EqualTo(TypeLines(kit)));
            Assert.That(SampleShapes(text), Is.EqualTo(SampleShapes(kit)));
            Assert.That(Bounds(text), Is.EqualTo(Bounds(kit)));
        });
    }

    [Test]
    public void ProducerHasTheNamesTypesAndLabelsOfTheKitSample()
    {
        var kit = NetTestKit.Text("metrics-sample-producer.txt");
        var text = NetTestExposition.Render(Producer());
        Assert.Multiple(() =>
        {
            Assert.That(TypeLines(text), Is.EqualTo(TypeLines(kit)));
            Assert.That(SampleShapes(text), Is.EqualTo(SampleShapes(kit)));
        });
    }

    [Test]
    public void ConsumerValuesAreCumulativeAndInSeconds()
    {
        var text = NetTestExposition.Render(Consumer());
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("nettest_records_total{tool=\"net-api\",side=\"consumer\",name=\"bench\",connection=\"2\"} 20\n"));
            Assert.That(text, Does.Contain("le=\"0.00005\"} 1\n"), "the negative lag enters as 0");
            Assert.That(text, Does.Contain("le=\"0.0001\"} 2\n"));
            Assert.That(text, Does.Contain("le=\"0.001\"} 4\n"));
            Assert.That(text, Does.Contain("le=\"1\"} 5\n"));
            Assert.That(text, Does.Contain("le=\"+Inf\"} 6\n"));
            Assert.That(text, Does.Contain("nettest_e2e_lag_seconds_count{tool=\"net-api\",side=\"consumer\",name=\"bench\"} 6\n"));
            Assert.That(text, Does.Contain("nettest_e2e_lag_negative_total{tool=\"net-api\",side=\"consumer\",name=\"bench\"} 1\n"));
            Assert.That(text, Does.Contain("nettest_connector_lag_seconds_total{tool=\"net-api\",side=\"consumer\",name=\"bench\"} 1.5\n"));
            Assert.That(text, Does.Contain("nettest_runtime_gc_seconds_total{tool=\"net-api\",side=\"consumer\",name=\"bench\"} 0.38\n"));
            Assert.That(text, Does.Contain("nettest_runtime_cpu_seconds_total{tool=\"net-api\",side=\"consumer\",name=\"bench\"} 365.4\n"));
            Assert.That(text, Does.Not.Contain("E-"), "no exponent in the numbers");
            Assert.That(text, Does.EndWith("\n"));
        });
    }

    [Test]
    public void ProducerValuesAreInSeconds()
    {
        var text = NetTestExposition.Render(Producer());
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("nettest_publish_seconds_total{tool=\"net-api\",side=\"producer\",name=\"bench\"} 86.1\n"));
            Assert.That(text, Does.Contain("nettest_schedule_slip_seconds{tool=\"net-api\",side=\"producer\",name=\"bench\"} 0.000012\n"));
            Assert.That(text, Does.Not.Contain("nettest_connector_lag_seconds_total"), "the lag is a metric of the consumer");
        });
    }

    [Test]
    public void AbsentValuesHaveNoSampleAndAbsentV2HasNoMetric()
    {
        var input = new NetTestMetricsInput
        {
            Side = NetTestMode.Producer,
            Connectors = new NetTestConnectorTotals(1, 2, 3, 4, null),
        };
        var text = NetTestExposition.Render(input);
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("# TYPE nettest_schedule_slip_seconds gauge\n"));
            Assert.That(text, Does.Not.Contain("nettest_schedule_slip_seconds{"));
            Assert.That(text, Does.Not.Contain("nettest_runtime_heap_used_bytes{"));
            Assert.That(text, Does.Not.Contain("nettest_connector_rtt_seconds_total"));
            Assert.That(text, Does.Contain("nettest_connector_read_bytes_total{"));
        });
    }

    [Test]
    public void LabelValuesAreEscaped()
    {
        var text = NetTestExposition.Render(new NetTestMetricsInput { Side = NetTestMode.Producer, Name = "a\"b\\c" });
        Assert.That(text, Does.Contain("name=\"a\\\"b\\\\c\""));
    }

    [Test]
    public void CumulativeCountsOfAnEmptyHistogramAreZero()
    {
        var counts = new long[3];
        new NetTestHistogram().CumulativeCounts(new long[] { 1, 10, 100 }, counts);
        Assert.That(counts, Is.EqualTo(new long[] { 0, 0, 0 }));
    }
}

#endif
