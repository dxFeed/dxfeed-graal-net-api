// <copyright file="LinesTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Globalization;
using System.Text.Json;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the formatter of the output lines against <c>lines.json</c>, byte for byte.
/// </summary>
[TestFixture]
public class LinesTest
{
    private static readonly JsonElement Kit = NetTestKit.Json("lines.json");

    private static IEnumerable<TestCaseData> GroupingCases() =>
        Kit.GetProperty("grouping").EnumerateArray()
            .Select(e => new TestCaseData(e).SetName("Grouping(" + e.GetProperty("text").GetString() + ")"));

    private static IEnumerable<TestCaseData> StatisticsCases() =>
        Kit.GetProperty("statistics").EnumerateArray()
            .Select((e, i) => new TestCaseData(e).SetName("Statistics" + i));

    private static IEnumerable<TestCaseData> RuntimeCases() =>
        Kit.GetProperty("runtime").EnumerateArray()
            .Select((e, i) => new TestCaseData(e).SetName("Runtime" + i));

    private static long? Nullable(JsonElement element, string name) =>
        element.GetProperty(name) is { ValueKind: JsonValueKind.Number } number ? number.GetInt64() : null;

    private static NetTestRuntimeSample Sample(JsonElement element) =>
        new(
            Nullable(element, "heap_used_bytes"),
            Nullable(element, "heap_committed_bytes"),
            Nullable(element, "gc_count"),
            Nullable(element, "gc_time_ms"),
            Nullable(element, "cpu_ns"));

    [TestCaseSource(nameof(GroupingCases))]
    public void AnIntegerIsGroupedByThousands(JsonElement entry) =>
        Assert.That(
            NetTestLines.Group(entry.GetProperty("value").GetInt64()),
            Is.EqualTo(entry.GetProperty("text").GetString()));

    [Test]
    public void TheGroupingDoesNotDependOnTheCurrentCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            // A culture with another separator and with an own negative sign.
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            Assert.Multiple(() =>
            {
                Assert.That(NetTestLines.Group(-1234567), Is.EqualTo("-1,234,567"));
                Assert.That(NetTestLines.Group(1000), Is.EqualTo("1,000"));
            });
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestCaseSource(nameof(StatisticsCases))]
    public void TheStatisticsBlockEqualsTheKit(JsonElement entry)
    {
        var side = entry.GetProperty("side").GetString() == "producer" ? NetTestMode.Producer : NetTestMode.Consumer;
        var key = side == NetTestMode.Producer ? "weighted_ns" : "lag_sum_ns";
        var instances = entry.GetProperty("instances").EnumerateArray()
            .Select(i => new NetTestInstanceSample(i.GetProperty("records").GetInt64(), i.GetProperty(key).GetInt64()))
            .ToArray();

        var lines = NetTestLines.StatisticsLines(
            side,
            entry.GetProperty("name").GetString()!,
            entry.GetProperty("interval_ns").GetInt64(),
            entry.GetProperty("connections").GetInt32(),
            instances);

        Assert.That(string.Join("\n", lines), Is.EqualTo(entry.GetProperty("text").GetString()));
    }

    [TestCaseSource(nameof(RuntimeCases))]
    public void TheRuntimeLineEqualsTheKit(JsonElement entry) =>
        Assert.That(
            NetTestLines.RuntimeLine(
                entry.GetProperty("name").GetString()!,
                entry.GetProperty("interval_ns").GetInt64(),
                Sample(entry.GetProperty("previous")),
                Sample(entry.GetProperty("current"))),
            Is.EqualTo(entry.GetProperty("text").GetString()));

    [Test]
    public void ANegativeLagIsDividedTowardZeroAndKeepsItsSign()
    {
        // The sum is -12,348,677 ns over 1,003 records: -12,312 ns, which is -12 us and not -13.
        var lines = NetTestLines.StatisticsLines(
            NetTestMode.Consumer,
            "x",
            10_000_000_000,
            1,
            new[] { new NetTestInstanceSample(1003, -12_348_677) });
        Assert.That(lines[0], Does.Contain("lag -12 us"));

        var big = NetTestLines.StatisticsLines(
            NetTestMode.Consumer,
            "x",
            1_000_000_000,
            0,
            new[] { new NetTestInstanceSample(1, -1_234_999) });
        Assert.That(big[1], Does.EndWith("lag -1,234 us"));
    }

    [Test]
    public void TheBlockAndItsRuntimeLineAreOneString()
    {
        var lines = NetTestLines.StatisticsLines(
            NetTestMode.Producer,
            "NetTest",
            10_000_000_000,
            0,
            new[] { new NetTestInstanceSample(100, 1000) }).ToList();
        lines.Add(NetTestLines.RuntimeLine("NetTest", 1, default, default));
        var text = NetTestLines.ToSingleWrite(lines, "\r\n");
        var parts = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
        Assert.Multiple(() =>
        {
            Assert.That(parts, Has.Length.EqualTo(4), "three lines and the empty rest after the last break");
            Assert.That(parts[3], Is.Empty);
            Assert.That(parts[2], Does.StartWith("{*NetTestRuntime-NetTest*} heap n/a of n/a, gc n/a, cpu n/a"));
        });
    }

    [Test]
    public void TheCapturedLinesOfTheSdkToolsHaveTheShapeOfTheKit()
    {
        var captured = Kit.GetProperty("captured").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(captured, Is.Not.Empty);
            foreach (var line in captured.Where(l => l.StartsWith("{*NetTestRuntime", StringComparison.Ordinal)))
            {
                Assert.That(line, Does.Match(@"^\{\*NetTestRuntime-[^*]+\*\} heap .* of .*, gc .*, cpu .*$"));
            }
        });
    }

    [Test]
    public void TheMetricsLineNamesTheBoundAddress() =>
        Assert.That(
            NetTestLines.MetricsLine("bench", "127.0.0.1", 9100),
            Is.EqualTo("{*NetTestMetrics-bench*} http://127.0.0.1:9100/metrics"));
}

#endif
