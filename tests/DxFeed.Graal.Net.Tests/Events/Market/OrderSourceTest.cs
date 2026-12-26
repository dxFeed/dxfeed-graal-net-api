// <copyright file="OrderSourceTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Market;

[TestFixture]
public class OrderSourceTest
{
    // The built-in sources of the Java OrderSource (QDS 3.360): name, the id of a special source (null when the id is
    // composed from the name), and whether Order, AnalyticOrder, OtcMarketsOrder and SpreadOrder are publishable on it
    // and whether it has a full order book.
    private static readonly object?[][] JavaSources =
    {
        new object?[] { "COMPOSITE_BID", 1, false, false, false, false, false },
        new object?[] { "COMPOSITE_ASK", 2, false, false, false, false, false },
        new object?[] { "REGIONAL_BID", 3, false, false, false, false, false },
        new object?[] { "REGIONAL_ASK", 4, false, false, false, false, false },
        new object?[] { "AGGREGATE_BID", 5, false, false, false, false, false },
        new object?[] { "AGGREGATE_ASK", 6, false, false, false, false, false },
        new object?[] { "COMPOSITE", 7, false, false, false, false, false },
        new object?[] { "REGIONAL", 8, false, false, false, false, false },
        new object?[] { "AGGREGATE", 9, false, false, false, false, false },
        new object?[] { "DEFAULT", 0, true, true, true, true, true },
        new object?[] { "NTV", null, true, false, false, false, true },
        new object?[] { "ntv", null, true, false, false, false, false },
        new object?[] { "NFX", null, true, false, false, false, false },
        new object?[] { "ESPD", null, true, false, false, false, false },
        new object?[] { "XNFI", null, true, false, false, false, false },
        new object?[] { "ICE", null, true, false, false, false, false },
        new object?[] { "ISE", null, true, false, false, true, false },
        new object?[] { "DEA", null, true, false, false, false, false },
        new object?[] { "DEX", null, true, false, false, false, false },
        new object?[] { "dex", null, true, false, false, false, false },
        new object?[] { "BYX", null, true, false, false, false, false },
        new object?[] { "BZX", null, true, false, false, false, false },
        new object?[] { "bzx", null, true, false, false, false, false },
        new object?[] { "BATE", null, true, false, false, false, false },
        new object?[] { "CHIX", null, true, false, false, false, false },
        new object?[] { "CEUX", null, true, false, false, false, false },
        new object?[] { "BXTR", null, true, false, false, false, false },
        new object?[] { "IST", null, true, false, false, false, false },
        new object?[] { "BI20", null, true, false, false, false, false },
        new object?[] { "ABE", null, true, false, false, false, false },
        new object?[] { "FAIR", null, true, false, false, false, false },
        new object?[] { "GLBX", null, true, true, false, false, false },
        new object?[] { "glbx", null, true, false, false, false, false },
        new object?[] { "ERIS", null, true, false, false, false, false },
        new object?[] { "XEUR", null, true, false, false, false, false },
        new object?[] { "xeur", null, true, false, false, false, false },
        new object?[] { "CFE", null, true, false, false, false, false },
        new object?[] { "C2OX", null, true, false, false, false, false },
        new object?[] { "SMFE", null, true, false, false, false, false },
        new object?[] { "smfe", null, true, false, false, false, false },
        new object?[] { "iex", null, true, false, false, false, false },
        new object?[] { "MEMX", null, true, false, false, false, false },
        new object?[] { "memx", null, true, false, false, false, false },
        new object?[] { "OCEA", null, true, false, false, false, false },
        new object?[] { "ocea", null, true, false, false, false, false },
        new object?[] { "pink", null, true, false, true, false, false },
        new object?[] { "ARCA", null, true, false, false, false, false },
        new object?[] { "arca", null, true, false, false, false, false },
        new object?[] { "CEDX", null, true, false, false, false, false },
        new object?[] { "cedx", null, true, false, false, false, false },
        new object?[] { "IGC", null, true, false, false, false, false },
        new object?[] { "igc", null, true, false, false, false, false },
        new object?[] { "EDX", null, true, false, false, false, false },
        new object?[] { "edx", null, true, false, false, false, false },
        new object?[] { "NUAM", null, true, false, false, false, true },
        new object?[] { "nuam", null, true, false, false, false, false },
        new object?[] { "MOON", null, true, false, false, false, false },
        new object?[] { "moon", null, true, false, false, false, false },
        new object?[] { "OTCM", null, true, false, false, false, false },
        new object?[] { "otcm", null, true, false, false, false, false },
        new object?[] { "BOSS", null, true, false, false, false, false },
        new object?[] { "boss", null, true, false, false, false, false },
        new object?[] { "NEO", null, true, false, false, false, false },
        new object?[] { "neo", null, true, false, false, false, false },
        new object?[] { "TSX", null, true, false, false, false, true },
        new object?[] { "tsx", null, true, false, false, false, false },
        new object?[] { "TSXV", null, true, false, false, false, true },
        new object?[] { "tsxv", null, true, false, false, false, false },
    };

    private static readonly int[] SpecialIds = Enumerable.Range(1, 9).ToArray();

    [TestCaseSource(nameof(JavaSources))]
    public void BuiltInSource_MatchesJava(
        string name,
        int? specialId,
        bool order,
        bool analyticOrder,
        bool otcMarketsOrder,
        bool spreadOrder,
        bool fullOrderBook)
    {
        var field = typeof(OrderSource).GetField(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        Assert.That(field, Is.Not.Null, $"OrderSource.{name}");
        var source = (OrderSource)field!.GetValue(null)!;
        var id = specialId ?? name.Aggregate(0, (current, c) => (current << 8) | c);
        Assert.Multiple(() =>
        {
            Assert.That(source.Name, Is.EqualTo(name));
            Assert.That(source.Id, Is.EqualTo(id));
            Assert.That(OrderSource.ValueOf(name), Is.SameAs(source));
            Assert.That(source.IsPublishable(typeof(Order)), Is.EqualTo(order));
            Assert.That(source.IsPublishable(typeof(AnalyticOrder)), Is.EqualTo(analyticOrder));
            Assert.That(source.IsPublishable(typeof(OtcMarketsOrder)), Is.EqualTo(otcMarketsOrder));
            Assert.That(source.IsPublishable(typeof(SpreadOrder)), Is.EqualTo(spreadOrder));
            Assert.That(source.IsFullOrderBook, Is.EqualTo(fullOrderBook));
            Assert.That(OrderSource.ValueOf(id), Is.SameAs(source));
        });
    }

    // Read the flags directly to keep the Java values, NuamOrder (0x20) and OrderImbalance (0x40) included.
    [TestCase("DEFAULT", 0x7F)]
    [TestCase("NTV", 0x51)]
    [TestCase("ARCA", 0x41)]
    [TestCase("NUAM", 0x71)]
    [TestCase("nuam", 0x21)]
    [TestCase("TSX", 0x11)]
    [TestCase("tsx", 0x01)]
    [TestCase("TSXV", 0x11)]
    [TestCase("tsxv", 0x01)]
    public void PublishFlags_WithoutDotNetEventTypes_MatchJava(string name, int pubFlags)
    {
        var source = OrderSource.ValueOf(name);
        var field = typeof(OrderSource).GetField("_pubFlags", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field!.GetValue(source), Is.EqualTo(pubFlags));
    }

    // In Java the OrderImbalance events are publishable on DEFAULT, NTV, ARCA and NUAM only.
    [Test]
    public void OrderImbalance_IsPublishableOnTheJavaSourcesOnly()
    {
        var publishable = JavaSources.Select(s => (string)s[0]!)
            .Where(name => OrderSource.ValueOf(name).IsPublishable(typeof(OrderImbalance)));

        Assert.Multiple(() =>
        {
            Assert.That(publishable, Is.EquivalentTo(new[] { "DEFAULT", "NTV", "ARCA", "NUAM" }));
            Assert.That(OrderSource.ValueOf("nuam").IsPublishable(typeof(OrderImbalance)), Is.False);
            Assert.That(OrderSource.GetEventTypeMask(typeof(OrderImbalance)), Is.EqualTo(0x40));
            Assert.Throws<ArgumentException>(() => OrderSource.GetEventTypeMask(typeof(Quote)));
        });
    }

    // In Java the NuamOrder events are publishable on DEFAULT, NUAM and nuam only.
    [Test]
    public void NuamOrder_IsPublishableOnTheJavaSourcesOnly()
    {
        var publishable = JavaSources.Select(s => (string)s[0]!)
            .Where(name => OrderSource.ValueOf(name).IsPublishable(typeof(NuamOrder)));

        Assert.Multiple(() =>
        {
            Assert.That(publishable, Is.EquivalentTo(new[] { "DEFAULT", "NUAM", "nuam" }));
            Assert.That(OrderSource.GetEventTypeMask(typeof(NuamOrder)), Is.EqualTo(0x20));
        });
    }

    [Test]
    public void BuiltInSources_AreExactlyTheJavaOnes()
    {
        var names = typeof(OrderSource)
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(f => f.FieldType == typeof(OrderSource))
            .Select(f => f.Name);
        Assert.That(names, Is.EquivalentTo(JavaSources.Select(s => (string)s[0]!)));
    }

    [Test]
    public void ManyCustomSources_DoNotReplaceBuiltInOnes()
    {
        var custom = Enumerable.Range(0, 1_000)
            .Select(i => OrderSource.ValueOf($"Z{(char)('a' + (i % 26))}{(char)('a' + (i / 26 % 26))}"))
            .ToList();
        Assert.Multiple(() =>
        {
            Assert.That(custom.Select(s => s.Name), Is.All.Length.EqualTo(3));
            Assert.That(custom.Select(s => s.IsPublishable(typeof(Order))), Is.All.False);
            Assert.That(OrderSource.ValueOf("neo"), Is.SameAs(OrderSource.neo));
            Assert.That(OrderSource.ValueOf(OrderSource.NTV.Id), Is.SameAs(OrderSource.NTV));
            Assert.That(OrderSource.ValueOf("COMPOSITE"), Is.SameAs(OrderSource.COMPOSITE));
        });
    }

    [Test]
    public void SpecialSourceIds_AreOneToNine()
    {
        Assert.Multiple(() =>
        {
            Assert.That(OrderSource.IsSpecialSourceId(0), Is.False);
            Assert.That(SpecialIds.Select(OrderSource.IsSpecialSourceId), Is.All.True);
            Assert.That(OrderSource.IsSpecialSourceId(10), Is.False);
            Assert.Throws<ArgumentException>(() => OrderSource.ValueOf(10));
        });
    }

    [TestCaseSource(nameof(SpecialIds))]
    public void SpecialSource_IsStoredInTheTop16BitsOfTheIndex(int id)
    {
        var source = OrderSource.ValueOf(id);
        var order = new Order("AAPL") { Index = 0x1234 };
        order.EventSource = source;
        var fromIndex = new Order("AAPL") { Index = ((long)id << 48) | 0x5678 };
        Assert.Multiple(() =>
        {
            Assert.That(order.Index, Is.EqualTo(((long)id << 48) | 0x1234));
            Assert.That(order.EventSource, Is.SameAs(source));
            Assert.That(fromIndex.EventSource, Is.SameAs(source));
            Assert.That(fromIndex.Index & 0xFFFF_FFFF_FFFF, Is.EqualTo(0x5678));
        });
    }

    [Test]
    public void ChangingSource_KeepsTheIndexBelowTheSource()
    {
        var order = new Order("AAPL") { Index = 0x1234 };
        order.EventSource = OrderSource.COMPOSITE;
        order.EventSource = OrderSource.NTV;
        var ntvIndex = order.Index;
        order.EventSource = OrderSource.AGGREGATE;
        Assert.Multiple(() =>
        {
            Assert.That(ntvIndex, Is.EqualTo(((long)OrderSource.NTV.Id << 32) | 0x1234));
            Assert.That(order.Index, Is.EqualTo((9L << 48) | 0x1234));
            Assert.That(order.EventSource, Is.SameAs(OrderSource.AGGREGATE));
        });
    }
}
