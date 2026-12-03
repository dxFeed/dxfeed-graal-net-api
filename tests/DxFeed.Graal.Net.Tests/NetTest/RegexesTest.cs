// <copyright file="RegexesTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Matches the lines of the formatter and the captured lines of the kit with the expressions of
/// <c>regexes.json</c>.
/// </summary>
[TestFixture]
public class RegexesTest
{
    private static readonly JsonElement Regexes = NetTestKit.Json("regexes.json").GetProperty("regexes");

    private static Regex Expression(string name) =>
        new(Regexes.GetProperty(name).GetString()!, RegexOptions.CultureInvariant);

    [Test]
    public void TheKitHasTheFiveExpressionsOfTheSpecification() =>
        Assert.That(
            Regexes.EnumerateObject().Select(p => p.Name),
            Is.EquivalentTo(new[] { "summary", "instance", "runtime", "metrics", "isolate_rejection" }));

    [Test]
    public void TheStatisticsBlocksOfTheKitMatchTheSummaryAndInstanceExpressions()
    {
        var summary = Expression("summary");
        var instance = Expression("instance");
        Assert.Multiple(() =>
        {
            foreach (var entry in NetTestKit.Json("lines.json").GetProperty("statistics").EnumerateArray())
            {
                var lines = entry.GetProperty("text").GetString()!.Split('\n');
                var name = entry.GetProperty("name").GetString();
                var match = summary.Match(lines[0]);
                Assert.That(match.Success, Is.True, lines[0]);
                Assert.That(match.Groups[2].Value, Is.EqualTo(name));
                Assert.That(match.Groups[5].Value, Is.EqualTo(lines.Length - 1 + string.Empty), "instances");
                foreach (var line in lines.Skip(1))
                {
                    Assert.That(instance.IsMatch(line), Is.True, line);
                }
            }
        });
    }

    [Test]
    public void TheRuntimeLinesOfTheKitMatchTheRuntimeExpression()
    {
        var runtime = Expression("runtime");
        Assert.Multiple(() =>
        {
            foreach (var entry in NetTestKit.Json("lines.json").GetProperty("runtime").EnumerateArray())
            {
                var text = entry.GetProperty("text").GetString()!;
                Assert.That(runtime.IsMatch(text), Is.True, text);
            }
        });
    }

    [Test]
    public void EveryCapturedLineMatchesOneExpression()
    {
        var all = new[] { "summary", "instance", "runtime", "isolate_rejection" }.Select(Expression).ToArray();
        Assert.Multiple(() =>
        {
            foreach (var line in NetTestKit.Json("lines.json").GetProperty("captured").EnumerateArray())
            {
                var text = line.GetString()!;
                Assert.That(all.Count(r => r.IsMatch(text)), Is.EqualTo(1), text);
            }
        });
    }

    [Test]
    public void TheMetricsLineOfTheFormatterMatchesTheMetricsExpression()
    {
        var metrics = Expression("metrics");
        var match = metrics.Match(NetTestLines.MetricsLine("bench", "[::1]", 9100));
        Assert.Multiple(() =>
        {
            Assert.That(match.Success, Is.True);
            Assert.That(match.Groups[1].Value, Is.EqualTo("bench"));
            Assert.That(match.Groups[2].Value, Is.EqualTo("[::1]"));
            Assert.That(match.Groups[3].Value, Is.EqualTo("9100"));
        });
    }

    [Test]
    public void TheFormatterLinesMatchWhateverTheValues()
    {
        var summary = Expression("summary");
        var instance = Expression("instance");
        var runtime = Expression("runtime");
        foreach (var side in new[] { NetTestMode.Producer, NetTestMode.Consumer })
        {
            var lines = NetTestLines.StatisticsLines(
                side,
                "a b",
                1_500_000_000,
                3,
                new[]
                {
                    new NetTestInstanceSample(123_456_789, -987_654_321_000),
                    new NetTestInstanceSample(0, 0),
                });
            Assert.Multiple(() =>
            {
                Assert.That(summary.IsMatch(lines[0]), Is.True, lines[0]);
                Assert.That(instance.IsMatch(lines[1]), Is.True, lines[1]);
                Assert.That(instance.IsMatch(lines[2]), Is.True, lines[2]);
            });
        }

        Assert.That(
            runtime.IsMatch(NetTestLines.RuntimeLine("a b", 10_000_000_000, default, new NetTestRuntimeSample(1L << 40, 1L << 41, 5, 6, 7))),
            Is.True);
    }

    [Test]
    public void TheIsolateRejectionLineOfTheSpecificationMatches()
    {
        var rejection = Expression("isolate_rejection");
        Assert.Multiple(() =>
        {
            Assert.That(
                rejection.IsMatch("NetTest: the isolate rejected one of the options: -Xmx64m -XX:+NetTestNoSuchOption"),
                Is.True);
            Assert.That(rejection.IsMatch("NetTest: the isolate rejected one of the options: "), Is.False);
            Assert.That(NetTestParser.ToolName, Is.EqualTo("NetTest"));
        });
    }
}

#endif
