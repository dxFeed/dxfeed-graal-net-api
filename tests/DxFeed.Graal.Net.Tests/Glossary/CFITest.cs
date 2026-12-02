// <copyright file="CFITest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Glossary;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Glossary;

[TestFixture]
public class CFITest
{
    private const string Code = "ESNTPB";

    [Test]
    public void Parse_RoundTripsThroughIntCode()
    {
        var cfi = CFI.Parse(Code);
        var fromInt = CFI.FromIntCode(cfi.IntCode);
        var equal = cfi.Equals(fromInt);
        Assert.Multiple(() =>
        {
            Assert.That(cfi.Code, Is.EqualTo(Code));
            Assert.That(cfi.ToString(), Is.EqualTo(Code));
            Assert.That(fromInt.Code, Is.EqualTo(Code));
            Assert.That(fromInt.IntCode, Is.EqualTo(cfi.IntCode));
            Assert.That(equal, Is.True);
            Assert.That(cfi, Is.EqualTo(fromInt));
            Assert.That(OperatorEquals(cfi, fromInt), Is.True);
            Assert.That(OperatorNotEquals(cfi, fromInt), Is.False);
            Assert.That(cfi.GetHashCode(), Is.EqualTo(fromInt.GetHashCode()));
        });
    }

    [Test]
    public void ShortAndEmptyCodes()
    {
        var empty = CFI.Empty;
        Assert.Multiple(() =>
        {
            Assert.That(CFI.Parse("ES").Code, Is.EqualTo("ESXXXX"));
            Assert.That(empty.Code, Is.EqualTo("XXXXXX"));
            Assert.That(CFI.Parse("XXXXXX"), Is.EqualTo(empty));
            Assert.That(CFI.Parse("XX"), Is.EqualTo(empty));
            Assert.That(CFI.Parse(string.Empty), Is.EqualTo(empty));
            Assert.That(CFI.Parse(null), Is.EqualTo(empty));
            Assert.That(CFI.FromIntCode(0), Is.EqualTo(empty));
            Assert.That(OperatorEquals(CFI.Parse(null), empty), Is.True);
            Assert.That(CFI.Empty, Is.SameAs(empty));
        });
    }

    [TestCase("!!!!!!")]
    [TestCase("esntpb")]
    [TestCase("ESNTPBX")]
    public void Parse_InvalidCode_ThrowsArgumentException(string code)
    {
        var e = Assert.Throws<ArgumentException>(() => CFI.Parse(code));
        Assert.That(e!.InnerException, Is.InstanceOf<JavaException>());
    }

    [Test]
    public void Parse_NulCharacter_IsRejectedNotTruncated() =>
        GlossaryTestUtil.AssertNulRejected(() => CFI.Parse("ES\0"), "code");

    [Test]
    public void FromIntCode_InvalidInt_ThrowsArgumentException()
    {
        var e = Assert.Throws<ArgumentException>(() => CFI.FromIntCode(-1));
        Assert.That(e!.InnerException, Is.InstanceOf<JavaException>());
    }

    [Test]
    public void ValuesOfTables_AreEqualAcrossCalls_UnknownValuesAreNot()
    {
        var cfi = CFI.Parse(Code);
        var first = cfi.Decipher();
        var second = cfi.Decipher();
        var unknownFirst = CFI.Parse("ESXXXX").Decipher()[2];
        var unknownSecond = CFI.Parse("ESXXXX").Decipher()[2];
        var categoriesEqual = first[0].Equals(second[0]);
        var unknownsEqual = unknownFirst.Equals(unknownSecond);
        var unknownEqualsItself = unknownFirst.Equals(unknownFirst);
        Assert.Multiple(() =>
        {
            Assert.That(categoriesEqual, Is.True);
            Assert.That(first[0].GetHashCode(), Is.EqualTo(second[0].GetHashCode()));
            Assert.That(first[0].Attribute, Is.EqualTo(second[0].Attribute));
            Assert.That(unknownFirst.Code, Is.EqualTo('X'));
            Assert.That(unknownFirst.Name, Is.EqualTo("Unknown"));
            Assert.That(unknownsEqual, Is.False);
            Assert.That(unknownEqualsItself, Is.True);
        });
    }

    [Test]
    public void Predicates_FollowCategory()
    {
        var equity = CFI.Parse(Code);
        var option = CFI.Parse("OPEFPS");
        Assert.Multiple(() =>
        {
            Assert.That(equity.Category, Is.EqualTo('E'));
            Assert.That(equity.Group, Is.EqualTo('S'));
            Assert.That(equity.IsEquity, Is.True);
            Assert.That(equity.IsDebtInstrument, Is.False);
            Assert.That(equity.IsEntitlement, Is.False);
            Assert.That(equity.IsOption, Is.False);
            Assert.That(equity.IsFuture, Is.False);
            Assert.That(equity.IsOther, Is.False);
            Assert.That(option.Category, Is.EqualTo('O'));
            Assert.That(option.IsOption, Is.True);
            Assert.That(option.IsEquity, Is.False);
            Assert.That(option.IsFuture, Is.False);
        });
    }

    [Test]
    public void Decipher_ReturnsSixNamedValues()
    {
        var values = CFI.Parse(Code).Decipher();
        Assert.That(values, Has.Count.EqualTo(6));
        Assert.Multiple(() =>
        {
            foreach (var value in values)
            {
                Assert.That(value, Is.Not.Null);
                Assert.That(value.Attribute, Is.Not.Null);
                Assert.That(value.Attribute.Name, Is.Not.Empty);
                Assert.That(value.Name, Is.Not.Empty);
                Assert.That(value.Description, Is.Not.Null);
                Assert.That(value.ToString(), Is.Not.Empty);
            }

            Assert.That(values[0].Code, Is.EqualTo('E'));
            Assert.That(values[1].Code, Is.EqualTo('S'));
        });
    }

    [Test]
    public void Decipher_ReturnsReadOnlyListPerCall()
    {
        var cfi = CFI.Parse(Code);
        var first = cfi.Decipher();
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.SameAs(cfi.Decipher()));
            Assert.Throws<NotSupportedException>(() => ((IList<CFI.Value>)first).Add(first[0]));
        });
    }

    [Test]
    public void AttributeValues_ContainTheValueOfTheAttribute()
    {
        var value = CFI.Parse(Code).Decipher()[0];
        var values = value.Attribute.Values;
        Assert.Multiple(() =>
        {
            Assert.That(values, Is.Not.Empty);
            Assert.That(values.Select(v => v.Code), Does.Contain(value.Code));
            Assert.That(values, Does.Contain(value));
            Assert.That(value.Attribute.Description, Is.Not.Null);
            Assert.That(value.Attribute.ToString(), Is.Not.Empty);
        });
    }

    [Test]
    public void Describe_IsNotEmpty()
    {
        var cfi = CFI.Parse(Code);
        Assert.Multiple(() =>
        {
            Assert.That(cfi.Describe(), Is.Not.Empty);
            Assert.That(CFI.Empty.Describe(), Is.Not.Empty);
        });
    }

    [Test]
    public void Equals_HandlesNullAndOtherTypes()
    {
        var cfi = CFI.Parse(Code);
        CFI? none = null;
        object text = Code;
        var equalsNull = cfi.Equals(none);
        var equalsString = cfi.Equals(text);
        var equalsOther = cfi.Equals(CFI.Parse("OPEFPS"));
        Assert.Multiple(() =>
        {
            Assert.That(equalsNull, Is.False);
            Assert.That(equalsString, Is.False);
            Assert.That(equalsOther, Is.False);
            Assert.That(OperatorEquals(cfi, none), Is.False);
            Assert.That(OperatorEquals(none, null), Is.True);
            Assert.That(OperatorNotEquals(cfi, CFI.Parse("OPEFPS")), Is.True);
        });
    }

    [Test]
    public void SharedInstance_IsSafeFromSeveralThreads()
    {
        var cfi = CFI.Parse(Code);
        var results = GlossaryTestUtil.RunConcurrently(
            8,
            () => (cfi.Code, cfi.IntCode, cfi.Category, cfi.GetHashCode(), cfi.IsEquity, cfi.Decipher().Count));
        Assert.That(results, Is.All.EqualTo((Code, cfi.IntCode, 'E', cfi.GetHashCode(), true, 6)));
    }

    [Test]
    public void Values_StayUsableAfterTheListIsGone()
    {
        var kept = new List<CFI.Value>();
        for (var i = 0; i < 1_000; i++)
        {
            var cfi = CFI.Parse($"E{(char)('A' + (i % 26))}{(char)('A' + ((i / 26) % 26))}XXX");
            kept.AddRange(cfi.Decipher());
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.Multiple(() =>
        {
            Assert.That(kept, Has.Count.EqualTo(6_000));
            Assert.That(kept.Select(v => v.Name), Is.All.Not.Empty);
            Assert.That(kept.Select(v => v.Attribute.Name), Is.All.Not.Empty);
        });
    }

    private static bool OperatorEquals(CFI? left, CFI? right) => left == right;

    private static bool OperatorNotEquals(CFI? left, CFI? right) => left != right;
}
