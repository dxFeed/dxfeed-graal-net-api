// <copyright file="AdditionalUnderlyingsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Glossary;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Glossary;

[TestFixture]
public class AdditionalUnderlyingsTest
{
    private const string Text = "FIS 53; US$ 45.46";

    [Test]
    public void Parse_KeepsTextAndBuildsMap()
    {
        var au = AdditionalUnderlyings.Parse(Text);
        Assert.Multiple(() =>
        {
            Assert.That(au.Text, Is.EqualTo(Text));
            Assert.That(au.Map, Is.EquivalentTo(new Dictionary<string, double> { ["FIS"] = 53, ["US$"] = 45.46 }));
            Assert.That(au.GetSpc("FIS"), Is.EqualTo(53));
            Assert.That(au.GetSpc("US$"), Is.EqualTo(45.46));
            Assert.That(au.GetSpc("IBM"), Is.EqualTo(0));
            Assert.That(au.GetSpc(null), Is.EqualTo(0));
            Assert.That(au.ToString(), Is.EqualTo(Text));
        });
    }

    [Test]
    public void StaticGetSpc_IsLenient()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AdditionalUnderlyings.GetSpc(Text, "US$"), Is.EqualTo(45.46));
            Assert.That(AdditionalUnderlyings.GetSpc(Text, "IBM"), Is.EqualTo(0));
            Assert.That(AdditionalUnderlyings.GetSpc(null, "FIS"), Is.EqualTo(0));
            Assert.That(AdditionalUnderlyings.GetSpc(string.Empty, "FIS"), Is.EqualTo(0));
            Assert.That(AdditionalUnderlyings.GetSpc(Text, null), Is.EqualTo(0));
            Assert.That(AdditionalUnderlyings.GetSpc("FIS x", "FIS"), Is.EqualTo(0));
        });
    }

    [Test]
    public void FromMap_SortsSymbolsAndEqualsParsed()
    {
        var au = AdditionalUnderlyings.FromMap(
            new Dictionary<string, double> { ["US$"] = 45.46, ["FIS"] = 53 });
        var parsed = AdditionalUnderlyings.Parse(Text);
        var equalsParsed = au.Equals(parsed);
        Assert.Multiple(() =>
        {
            Assert.That(au.Text, Is.EqualTo(Text));
            Assert.That(au.Map, Is.EquivalentTo(parsed.Map));
            Assert.That(au, Is.EqualTo(parsed));
            Assert.That(equalsParsed, Is.True);
            Assert.That(GlossaryTestUtil.OperatorEquals(au, parsed), Is.True);
            Assert.That(GlossaryTestUtil.OperatorNotEquals(au, parsed), Is.False);
            Assert.That(au.GetHashCode(), Is.EqualTo(parsed.GetHashCode()));
        });
    }

    [Test]
    public void Parse_UnsortedText_IsKeptAndNotEqualToSorted()
    {
        var unsorted = AdditionalUnderlyings.Parse("US$ 45.46; FIS 53");
        Assert.Multiple(() =>
        {
            Assert.That(unsorted.Text, Is.EqualTo("US$ 45.46; FIS 53"));
            Assert.That(unsorted, Is.Not.EqualTo(AdditionalUnderlyings.Parse(Text)));
            Assert.That(GlossaryTestUtil.OperatorNotEquals(unsorted, AdditionalUnderlyings.Parse(Text)), Is.True);
        });
    }

    [Test]
    public void EmptyInputs_GiveEmpty()
    {
        var empty = AdditionalUnderlyings.Empty;
        Assert.Multiple(() =>
        {
            Assert.That(empty.Text, Is.Empty);
            Assert.That(empty.Map, Is.Empty);
            Assert.That(AdditionalUnderlyings.Parse(null), Is.EqualTo(empty));
            Assert.That(AdditionalUnderlyings.Parse(string.Empty), Is.EqualTo(empty));
            Assert.That(AdditionalUnderlyings.FromMap(null), Is.EqualTo(empty));
            Assert.That(AdditionalUnderlyings.FromMap(new Dictionary<string, double>()), Is.EqualTo(empty));
            Assert.That(AdditionalUnderlyings.Empty, Is.SameAs(empty));
        });
    }

    [TestCase("FIS x")]
    [TestCase("FIS 53;")]
    [TestCase("FIS 53;US$ 45.46")]
    [TestCase("FIS  53")]
    public void Parse_MalformedText_ThrowsArgumentException(string text)
    {
        var e = Assert.Throws<ArgumentException>(() => AdditionalUnderlyings.Parse(text));
        Assert.That(e!.InnerException, Is.InstanceOf<JavaException>());
    }

    [Test]
    public void FromMap_InvalidEntries_ThrowArgumentException()
    {
        Assert.Multiple(() =>
        {
            AssertJavaArgument(() => AdditionalUnderlyings.FromMap(Map(string.Empty, 1)));
            AssertJavaArgument(() => AdditionalUnderlyings.FromMap(Map("A;B", 1)));
            AssertJavaArgument(() => AdditionalUnderlyings.FromMap(Map("A B", 1)));
            AssertJavaArgument(() => AdditionalUnderlyings.FromMap(Map("A", double.NaN)));
            var nullKey = Assert.Throws<ArgumentException>(() =>
                AdditionalUnderlyings.FromMap(new[] { new KeyValuePair<string, double>(null!, 1) }));
            Assert.That(nullKey!.InnerException, Is.Null);
        });
    }

    [Test]
    public void NulCharacter_IsRejectedNotTruncated()
    {
        var au = AdditionalUnderlyings.Parse(Text);
        Assert.Multiple(() =>
        {
            GlossaryTestUtil.AssertNulRejected(() => AdditionalUnderlyings.Parse("FIS 53\0; US$ 1"), "text");
            GlossaryTestUtil.AssertNulRejected(() => AdditionalUnderlyings.FromMap(Map("FIS\0X", 53)), "map");
            GlossaryTestUtil.AssertNulRejected(() => AdditionalUnderlyings.GetSpc("FIS 53\0x", "FIS"), "text");
            Assert.That(AdditionalUnderlyings.GetSpc(Text, "FIS\0"), Is.EqualTo(0));
            Assert.That(au.GetSpc("FIS\0"), Is.EqualTo(0));
        });
    }

    [Test]
    public void NonAsciiSymbols_RoundTrip()
    {
        const string text = "АБ 1.5; 股票 2; 😀 3";
        var au = AdditionalUnderlyings.Parse(text);
        var built = AdditionalUnderlyings.FromMap(au.Map);
        Assert.Multiple(() =>
        {
            Assert.That(au.Text, Is.EqualTo(text));
            Assert.That(au.Map, Is.EquivalentTo(new Dictionary<string, double>
            {
                ["АБ"] = 1.5, ["股票"] = 2, ["😀"] = 3,
            }));
            Assert.That(au.GetSpc("股票"), Is.EqualTo(2));
            Assert.That(AdditionalUnderlyings.GetSpc(text, "😀"), Is.EqualTo(3));
            Assert.That(built.Map, Is.EquivalentTo(au.Map));
        });
    }

    [Test]
    public void DuplicateSymbols_FollowJava()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AdditionalUnderlyings.Parse("A 1; A 2").GetSpc("A"), Is.EqualTo(1));
            Assert.That(AdditionalUnderlyings.GetSpc("A 1; A 2", "A"), Is.EqualTo(2));
        });
    }

    [Test]
    public void Map_IsReadOnly()
    {
        var map = AdditionalUnderlyings.Parse(Text).Map;
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, double>)map).Add("IBM", 1));
    }

    [Test]
    public void Equals_HandlesNullAndOtherTypes()
    {
        var au = AdditionalUnderlyings.Parse(Text);
        AdditionalUnderlyings? none = null;
        object text = Text;
        var equalsNull = au.Equals(none);
        var equalsString = au.Equals(text);
        Assert.Multiple(() =>
        {
            Assert.That(equalsNull, Is.False);
            Assert.That(equalsString, Is.False);
            Assert.That(GlossaryTestUtil.OperatorEquals(au, none), Is.False);
            Assert.That(GlossaryTestUtil.OperatorEquals(none, null), Is.True);
        });
    }

    [Test]
    public void SharedInstance_IsSafeFromSeveralThreads()
    {
        var au = AdditionalUnderlyings.Parse(Text);
        var results = GlossaryTestUtil.RunConcurrently(8, () => (au.Text, au.Map.Count, au.GetHashCode(), au.GetSpc("US$")));
        Assert.That(results, Is.All.EqualTo((Text, 2, au.GetHashCode(), 45.46)));
    }

    [Test]
    public void ManyObjects_AreReleasedWithoutErrors()
    {
        for (var i = 0; i < 10_000; i++)
        {
            _ = AdditionalUnderlyings.Parse($"S{i} {i}").Text;
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        Assert.That(AdditionalUnderlyings.Parse(Text).GetSpc("FIS"), Is.EqualTo(53));
    }

    private static Dictionary<string, double> Map(string symbol, double value) =>
        new() { [symbol] = value };

    private static void AssertJavaArgument(TestDelegate action)
    {
        var e = Assert.Throws<ArgumentException>(action);
        Assert.That(e!.InnerException, Is.InstanceOf<JavaException>());
    }
}
