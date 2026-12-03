// <copyright file="HistogramVectorsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the HdrHistogram port against <c>histogram-vectors.json</c>, which pins the values that Java's
/// HdrHistogram 2.1 gives.
/// </summary>
[TestFixture]
public class HistogramVectorsTest
{
    private static readonly JsonElement Kit = NetTestKit.Json("histogram-vectors.json");

    private static readonly (string Key, double Percentile)[] Percentiles =
    {
        ("p50_ns", 50.0), ("p90_ns", 90.0), ("p99_ns", 99.0), ("p999_ns", 99.9), ("p9999_ns", 99.99),
    };

    private static IEnumerable<TestCaseData> VectorCases() =>
        Kit.GetProperty("vectors").EnumerateArray()
            .Select((v, i) => new TestCaseData(v).SetName($"Vector{i}"));

    /// <summary>
    /// Records the <c>recorded_range</c> or the <c>recorded</c> pairs of a vector.
    /// </summary>
    private static NetTestHistogram Recorded(JsonElement vector)
    {
        var histogram = new NetTestHistogram();
        if (vector.TryGetProperty("recorded_range", out var range))
        {
            for (var value = range.GetProperty("from").GetInt64(); value <= range.GetProperty("to").GetInt64(); value++)
            {
                for (var n = 0; n < range.GetProperty("count_each").GetInt32(); n++)
                {
                    histogram.Record(value);
                }
            }
        }

        if (vector.TryGetProperty("recorded", out var pairs))
        {
            foreach (var pair in pairs.EnumerateArray())
            {
                for (var n = 0L; n < pair[1].GetInt64(); n++)
                {
                    histogram.Record(pair[0].GetInt64());
                }
            }
        }

        return histogram;
    }

    [Test]
    public void TheLayoutIsTheOneOfTheSpecification()
    {
        var layout = Kit.GetProperty("histogram");
        Assert.Multiple(() =>
        {
            Assert.That(layout.GetProperty("lowest").GetInt64(), Is.EqualTo(NetTestHistogram.Lowest));
            Assert.That(layout.GetProperty("highest").GetInt64(), Is.EqualTo(NetTestHistogram.Highest));
            Assert.That(layout.GetProperty("digits").GetInt32(), Is.EqualTo(NetTestHistogram.Digits));
        });
    }

    [TestCaseSource(nameof(VectorCases))]
    public void TheVectorGivesItsCountAndPercentiles(JsonElement vector)
    {
        var histogram = Recorded(vector);
        Assert.Multiple(() =>
        {
            Assert.That(histogram.Count, Is.EqualTo(vector.GetProperty("count").GetInt64()));
            foreach (var (key, percentile) in Percentiles)
            {
                Assert.That(histogram.ValueAtPercentile(percentile), Is.EqualTo(vector.GetProperty(key).GetInt64()), key);
            }
        });
    }

    [Test]
    public void AnEmptyHistogramGivesZero()
    {
        var histogram = new NetTestHistogram();
        Assert.Multiple(() =>
        {
            Assert.That(histogram.Count, Is.EqualTo(0));
            Assert.That(histogram.Max, Is.EqualTo(0));
            Assert.That(histogram.ValueAtPercentile(50), Is.EqualTo(0));
            Assert.That(histogram.ValueAtPercentile(0), Is.EqualTo(0));
        });
    }

    [Test]
    public void ANegativeValueEntersAsZeroAndAValueAboveTheHighestAsTheHighest()
    {
        var histogram = new NetTestHistogram();
        histogram.Record(-5);
        histogram.Record(long.MinValue);
        Assert.Multiple(() =>
        {
            Assert.That(histogram.Count, Is.EqualTo(2));
            Assert.That(histogram.ValueAtPercentile(100), Is.EqualTo(0));
            Assert.That(histogram.Max, Is.EqualTo(0));
        });

        histogram.Record(NetTestHistogram.Highest + 1);
        histogram.Record(long.MaxValue);
        var top = histogram.ValueAtPercentile(100);
        Assert.Multiple(() =>
        {
            Assert.That(histogram.Count, Is.EqualTo(4));

            // The bucket of the highest value is under 0.1% wide, so the result stays within it.
            Assert.That(top, Is.GreaterThanOrEqualTo(NetTestHistogram.Highest));
            Assert.That(top - NetTestHistogram.Highest, Is.LessThan(NetTestHistogram.Highest / 1000));
            Assert.That(histogram.Max, Is.EqualTo(top));
            Assert.That(histogram.ValueAtPercentile(75), Is.EqualTo(top));
            Assert.That(histogram.ValueAtPercentile(50), Is.EqualTo(0));
        });
    }

    [Test]
    public void AValueKeepsThreeSignificantDigits()
    {
        foreach (var value in new long[]
                 {
                     1, 2047, 2048, 4095, 381_000, 1_000_000, 123_456_789, 3_000_000_000, NetTestHistogram.Highest,
                 })
        {
            var histogram = new NetTestHistogram();
            histogram.Record(value);
            var highest = histogram.ValueAtPercentile(50);
            var lowest = histogram.ValueAtPercentile(0);
            Assert.Multiple(() =>
            {
                Assert.That(highest, Is.InRange(value, value + (value / 1000)), "highest equivalent of " + value);
                Assert.That(lowest, Is.InRange(value - (value / 1000), value), "lowest equivalent of " + value);
                Assert.That(histogram.Max, Is.EqualTo(highest), "max of " + value);
            });
        }
    }

    [Test]
    public void AddSumsTheCountsAndThePercentilesFollow()
    {
        var vectors = Kit.GetProperty("vectors").EnumerateArray().ToArray();
        var total = new NetTestHistogram();
        var reversed = new NetTestHistogram();
        foreach (var vector in vectors)
        {
            total.Add(Recorded(vector));
        }

        foreach (var vector in vectors.Reverse())
        {
            reversed.Add(Recorded(vector));
        }

        Assert.Multiple(() =>
        {
            Assert.That(total.Count, Is.EqualTo(vectors.Sum(v => v.GetProperty("count").GetInt64())));
            Assert.That(total.Max, Is.EqualTo(reversed.Max));
            foreach (var (_, percentile) in Percentiles)
            {
                Assert.That(total.ValueAtPercentile(percentile), Is.EqualTo(reversed.ValueAtPercentile(percentile)));
            }
        });

        // The added histogram stays as it is, and a histogram can be added to a copy of itself.
        var other = Recorded(vectors[1]);
        var sum = Recorded(vectors[1]);
        sum.Add(other);
        Assert.Multiple(() =>
        {
            Assert.That(sum.Count, Is.EqualTo(2));
            Assert.That(other.Count, Is.EqualTo(1));
            Assert.That(sum.ValueAtPercentile(50), Is.EqualTo(other.ValueAtPercentile(50)));
        });
    }

    [Test]
    public void ResetForgetsEverythingAndTheHistogramIsReusable()
    {
        var histogram = Recorded(Kit.GetProperty("vectors")[2]);
        Assert.That(histogram.Count, Is.GreaterThan(0));
        histogram.Reset();
        Assert.Multiple(() =>
        {
            Assert.That(histogram.Count, Is.EqualTo(0));
            Assert.That(histogram.Max, Is.EqualTo(0));
            Assert.That(histogram.ValueAtPercentile(99), Is.EqualTo(0));
        });

        histogram.Record(381_000);
        Assert.That(histogram.ValueAtPercentile(50), Is.EqualTo(381_183));
    }

    [Test]
    public void APercentileAbove100IsTheMaximum()
    {
        var histogram = new NetTestHistogram();
        foreach (var value in new long[] { 10, 20, 30 })
        {
            histogram.Record(value);
        }

        Assert.Multiple(() =>
        {
            Assert.That(histogram.ValueAtPercentile(250), Is.EqualTo(histogram.ValueAtPercentile(100)));
            Assert.That(histogram.ValueAtPercentile(100), Is.EqualTo(30));
            Assert.That(histogram.ValueAtPercentile(0), Is.EqualTo(10));
        });
    }
}

#endif
