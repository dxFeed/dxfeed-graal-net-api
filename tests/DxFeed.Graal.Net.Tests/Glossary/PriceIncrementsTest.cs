// <copyright file="PriceIncrementsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using DxFeed.Graal.Net.Glossary;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Glossary;

[TestFixture]
public class PriceIncrementsTest
{
    private const double RelativeTolerance = 1e-12;
    private const double ZeroTolerance = 1e-30;

    private static readonly PriceIncrements LogicA = PriceIncrements.Parse("0.01");
    private static readonly PriceIncrements LogicB = PriceIncrements.Parse("0.0001 1; 0.01");
    private static readonly PriceIncrements Crypto = PriceIncrements.Parse("1E-18");

    [TestCase("0.00000001")]
    public void Precision_IncrementPriceFollowsLastDigit(string text)
    {
        var pi = PriceIncrements.Parse(text);
        AssertNear(pi.IncrementPrice(0.60618514, 1), 0.60618515);
        var random = new Random(20261202);
        for (var i = 0; i < 5000; i++)
        {
            var x = (long)(random.NextDouble() * 1e8);
            AssertNear(pi.IncrementPrice(x / 1e8, 1), (x + 1) / 1e8);
        }
    }

    [TestCase(0.0001, 1, 1.00000000000001E-4)]
    [TestCase(1E-9, 1, 1.000000001E-9)]
    [TestCase(1E-18, 1, 2E-18)]
    [TestCase(1E-18, -1, 0.0)]
    [TestCase(1E-9, -1, 9.99999999E-10)]
    [TestCase(0.0, 1, 1E-18)]
    [TestCase(0.0, -1, -1E-18)]
    [TestCase(1E-15, -1, 9.99E-16)]
    [TestCase(1E-16, -1, 9.9E-17)]
    [TestCase(1E-17, -1, 9.0E-18)]
    public void SmallPrecision_IncrementPrice(double price, int direction, double expected) =>
        AssertNear(Crypto.IncrementPrice(price, direction), expected);

    [TestCase(1.0, 1)]
    [TestCase(0.1, 1)]
    [TestCase(0.01, 1)]
    [TestCase(0.001, 1)]
    [TestCase(10.0, 1)]
    [TestCase(1E2, 1)]
    [TestCase(1E3, 1)]
    [TestCase(1E4, 1)]
    [TestCase(1.0, -1)]
    [TestCase(0.1, -1)]
    [TestCase(10.0, -1)]
    [TestCase(1E4, -1)]
    public void OverPrecision_IncrementPriceKeepsPrice(double price, int direction) =>
        AssertNear(Crypto.IncrementPrice(price, direction), price);

    [TestCase(100000000.123456789, 0)]
    [TestCase(100.12345678, 4)]
    [TestCase(0.12345678912345678, 7)]
    [TestCase(0.000100001, 9)]
    [TestCase(0.000100000000000001, 4)]
    public void ComputePrecision_FromIncrement(double increment, int precision) =>
        Assert.That(PriceIncrements.FromIncrement(increment).GetPricePrecision(), Is.EqualTo(precision));

    [Test]
    public void ComputePrecision_PowersOfTen()
    {
        Assert.Multiple(() =>
        {
            for (var i = 0; i <= 18; i++)
            {
                var value = double.Parse("1E-" + i, CultureInfo.InvariantCulture);
                Assert.That(PriceIncrements.FromIncrement(value).GetPricePrecision(), Is.EqualTo(i), $"i = {i}");
            }
        });
    }

    [Test]
    public void ComputePrecision_ByPriceRange()
    {
        var pi = PriceIncrements.Parse("1E-10 1E-5; 0.01");
        Assert.Multiple(() =>
        {
            Assert.That(pi.GetPricePrecision(1.0000000000100001E-5), Is.EqualTo(2));
            Assert.That(pi.GetPricePrecision(1.00000000001E-5), Is.EqualTo(10));
        });
    }

    [Test]
    public void Crypto_TextPrecisionAndIncrement()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Crypto.Text, Is.EqualTo("1E-18"));
            Assert.That(Crypto.Increments, Is.EqualTo(new[] { 1E-18 }));
            Assert.That(PriceIncrements.FromIncrement(1E-18).Text, Is.EqualTo(Crypto.Text));
            Assert.That(PriceIncrements.FromIncrements(new[] { 1E-18 }).Text, Is.EqualTo(Crypto.Text));
            Assert.That(Crypto.GetPricePrecision(), Is.EqualTo(18));
            Assert.That(Crypto.GetPricePrecision(0.12345), Is.EqualTo(18));
            AssertNear(Crypto.GetPriceIncrement(double.NaN), 1E-18);
            AssertNear(Crypto.GetPriceIncrement(1E-10), 1E-18);
            AssertNear(Crypto.GetPriceIncrement(1E10), 1E-18);
        });
    }

    [TestCase(1.1E-15, 1.1E-15)]
    [TestCase(1.01E-15, 1.01E-15)]
    [TestCase(1.001E-15, 1.001E-15)]
    [TestCase(1.0001E-15, 1.001E-15)]
    [TestCase(1.00012345E-15, 1.001E-15)]
    public void Crypto_RoundPriceUp(double price, double expected) =>
        AssertNear(Crypto.RoundPrice(price, 1), expected);

    [TestCase(1.1E-15, 1.1E-15)]
    [TestCase(1.01E-15, 1.01E-15)]
    [TestCase(1.001E-15, 1.001E-15)]
    [TestCase(1.0001E-15, 1E-15)]
    [TestCase(1.00012345E-15, 1E-15)]
    public void Crypto_RoundPriceDown(double price, double expected) =>
        AssertNear(Crypto.RoundPrice(price, -1), expected);

    [TestCase(1E-15, 1, 1.001E-15)]
    [TestCase(1E-15, -1, 9.99E-16)]
    [TestCase(1.0, 1, 1.0)]
    [TestCase(0.1, 1, 0.1)]
    [TestCase(0.01, 1, 0.01)]
    [TestCase(0.001, 1, 0.001)]
    [TestCase(1.23456E-10, 1, 1.23456001E-10)]
    [TestCase(1.23456789E-15, 1, 1.236E-15)]
    [TestCase(1.23456788E-10, 1, 1.23456789E-10)]
    public void Crypto_IncrementPrice(double price, int direction, double expected) =>
        AssertNear(Crypto.IncrementPrice(price, direction), expected);

    [TestCase(4, 1.00000000000001E-4)]
    [TestCase(5, 1.0000000000001E-5)]
    [TestCase(6, 1.000000000001E-6)]
    [TestCase(7, 1.00000000001E-7)]
    [TestCase(8, 1.0000000001E-8)]
    [TestCase(9, 1.000000001E-9)]
    [TestCase(10, 1.00000001E-10)]
    [TestCase(11, 1.0000001E-11)]
    [TestCase(12, 1.000001E-12)]
    [TestCase(13, 1.00001E-13)]
    [TestCase(14, 1.0001E-14)]
    [TestCase(15, 1.001E-15)]
    [TestCase(16, 1.01E-16)]
    [TestCase(17, 1.1E-17)]
    [TestCase(18, 2E-18)]
    public void Crypto_IncrementPriceOfPowerOfTen(int k, double expected) =>
        AssertNear(Crypto.IncrementPrice(double.Parse("1E-" + k, CultureInfo.InvariantCulture), 1), expected);

    [Test]
    public void LogicA_Increments()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LogicA.Text, Is.EqualTo("0.01"));
            Assert.That(LogicA.Increments, Is.EqualTo(new[] { 0.01 }));
            Assert.That(PriceIncrements.FromIncrement(0.01).Text, Is.EqualTo(LogicA.Text));
            Assert.That(PriceIncrements.FromIncrements(new[] { 0.01 }).Text, Is.EqualTo(LogicA.Text));
            AssertNear(LogicA.GetPriceIncrement(), 0.01);
            foreach (var price in new[] { 0.01, double.NaN, 0.1234, -0.1234, 1234, -1234 })
            {
                AssertNear(LogicA.GetPriceIncrement(price), 0.01);
                Assert.That(LogicA.GetPricePrecision(price), Is.EqualTo(2));
            }

            Assert.That(LogicA.GetPricePrecision(), Is.EqualTo(2));
        });
    }

    [TestCase(0.1234, 0.12)]
    [TestCase(-0.1234, -0.12)]
    public void LogicA_RoundPrice(double price, double expected) =>
        AssertNear(LogicA.RoundPrice(price), expected);

    [TestCase(0.1234, 1, 0.13)]
    [TestCase(0.1234, -1, 0.12)]
    [TestCase(-0.1234, 1, -0.12)]
    [TestCase(-0.1234, -1, -0.13)]
    public void LogicA_RoundPriceDirection(double price, int direction, double expected) =>
        AssertNear(LogicA.RoundPrice(price, direction), expected);

    [TestCase(0.1234, 1, 0.13)]
    [TestCase(0.1234, -1, 0.11)]
    [TestCase(-0.1234, 1, -0.11)]
    [TestCase(-0.1234, -1, -0.13)]
    public void LogicA_IncrementPrice(double price, int direction, double expected) =>
        AssertNear(LogicA.IncrementPrice(price, direction), expected);

    [Test]
    public void LogicB_IncrementsAndPrecisions()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LogicB.Text, Is.EqualTo("0.0001 1; 0.01"));
            Assert.That(LogicB.Increments, Is.EqualTo(new[] { 0.0001, 1.0, 0.01 }));
            Assert.That(PriceIncrements.FromIncrements(new[] { 0.0001, 1.0, 0.01 }).Text, Is.EqualTo(LogicB.Text));
            AssertNear(LogicB.GetPriceIncrement(), 0.0001);
            foreach (var price in new[] { double.NaN, 0.1234, -0.1234 })
            {
                AssertNear(LogicB.GetPriceIncrement(price), 0.0001);
                Assert.That(LogicB.GetPricePrecision(price), Is.EqualTo(4));
            }

            AssertNear(LogicB.GetPriceIncrement(1, -1), 0.0001);
            AssertNear(LogicB.GetPriceIncrement(1, 1), 0.01);
            AssertNear(LogicB.GetPriceIncrement(1), 0.0001);
            AssertNear(LogicB.GetPriceIncrement(1234), 0.01);
            AssertNear(LogicB.GetPriceIncrement(-1234), 0.01);
            Assert.That(LogicB.GetPricePrecision(), Is.EqualTo(4));
            Assert.That(LogicB.GetPricePrecision(1), Is.EqualTo(4));
            Assert.That(LogicB.GetPricePrecision(1234), Is.EqualTo(2));
            Assert.That(LogicB.GetPricePrecision(-1234), Is.EqualTo(2));
        });
    }

    [TestCase(0.1234, 0.1234)]
    [TestCase(0.123456, 0.1235)]
    [TestCase(-0.1234, -0.1234)]
    [TestCase(-0.123456, -0.1235)]
    [TestCase(7.1234, 7.12)]
    [TestCase(7.123456, 7.12)]
    [TestCase(-7.1234, -7.12)]
    [TestCase(-7.123456, -7.12)]
    public void LogicB_RoundPrice(double price, double expected) =>
        AssertNear(LogicB.RoundPrice(price), expected);

    [TestCase(0.123456, 1, 0.1235)]
    [TestCase(0.123456, -1, 0.1234)]
    [TestCase(-0.123456, 1, -0.1234)]
    [TestCase(-0.123456, -1, -0.1235)]
    [TestCase(7.123456, 1, 7.13)]
    [TestCase(7.123456, -1, 7.12)]
    [TestCase(-7.123456, 1, -7.12)]
    [TestCase(-7.123456, -1, -7.13)]
    public void LogicB_RoundPriceDirection(double price, int direction, double expected) =>
        AssertNear(LogicB.RoundPrice(price, direction), expected);

    [TestCase(0.1234, 1, 0.1235)]
    [TestCase(0.1234, -1, 0.1233)]
    [TestCase(0.123456, 1, 0.1236)]
    [TestCase(0.123456, -1, 0.1234)]
    [TestCase(7.123456, 1, 7.13)]
    [TestCase(7.123456, -1, 7.11)]
    public void LogicB_IncrementPrice(double price, int direction, double expected) =>
        AssertNear(LogicB.IncrementPrice(price, direction), expected);

    [TestCase(0.123456, 1, 7.0, 7.12)]
    [TestCase(0.123456, -1, 7.0, -6.88)]
    [TestCase(-7.123456, 1, 7.0, -0.1235)]
    [TestCase(7.123456, -1, 7.0, 0.1235)]
    public void LogicB_IncrementPriceWithStep(double price, int direction, double step, double expected) =>
        AssertNear(LogicB.IncrementPrice(price, direction, step), expected);

    [TestCase(0.12500005, 0.13)]
    [TestCase(0.12500000005, 0.12)]
    [TestCase(0.12499995, 0.12)]
    [TestCase(0.12499999995, 0.12)]
    [TestCase(0.11500005, 0.12)]
    [TestCase(0.11500000005, 0.12)]
    [TestCase(0.11499995, 0.11)]
    [TestCase(0.11499999995, 0.12)]
    public void Round_Nearest(double price, double expected)
    {
        Assert.Multiple(() =>
        {
            AssertNear(LogicA.RoundPrice(price), expected);
            AssertNear(LogicA.RoundPrice(-price), -expected);
        });
    }

    [TestCase(0.12000005, 0.12, 0.12, 0.13)]
    [TestCase(0.12000000005, 0.12, 0.12, 0.12)]
    [TestCase(0.11999995, 0.11, 0.12, 0.12)]
    [TestCase(0.11999999995, 0.12, 0.12, 0.12)]
    [TestCase(-0.12000005, -0.13, -0.12, -0.12)]
    [TestCase(-0.12000000005, -0.12, -0.12, -0.12)]
    [TestCase(-0.11999995, -0.12, -0.12, -0.11)]
    [TestCase(-0.11999999995, -0.12, -0.12, -0.12)]
    public void Round_Direction(double price, double down, double nearest, double up)
    {
        Assert.Multiple(() =>
        {
            AssertNear(LogicA.RoundPrice(price, -1), down);
            AssertNear(LogicA.RoundPrice(price, 0), nearest);
            AssertNear(LogicA.RoundPrice(price, 1), up);
        });
    }

    [TestCase(0.12000005, 0.13, 0.12, 0.13, 0.12, 0.12, 0.12, 0.12)]
    [TestCase(0.12000000005, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12)]
    [TestCase(0.11999995, 0.12, 0.11, 0.12, 0.11, 0.12, 0.12, 0.12)]
    [TestCase(0.11999999995, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12)]
    [TestCase(-0.12000005, -0.13, -0.12, -0.12, -0.13, -0.12, -0.12, -0.12)]
    [TestCase(-0.12000000005, -0.12, -0.12, -0.12, -0.12, -0.12, -0.12, -0.12)]
    [TestCase(-0.11999995, -0.12, -0.11, -0.11, -0.12, -0.12, -0.12, -0.12)]
    [TestCase(-0.11999999995, -0.12, -0.12, -0.12, -0.12, -0.12, -0.12, -0.12)]
    [TestCase(0.12500005, 0.13, 0.12, 0.13, 0.12, 0.13, 0.13, 0.13)]
    [TestCase(0.12500000005, 0.13, 0.12, 0.13, 0.12, 0.13, 0.12, 0.12)]
    [TestCase(0.12499995, 0.13, 0.12, 0.13, 0.12, 0.12, 0.12, 0.12)]
    [TestCase(0.12499999995, 0.13, 0.12, 0.13, 0.12, 0.13, 0.12, 0.12)]
    [TestCase(0.11500005, 0.12, 0.11, 0.12, 0.11, 0.12, 0.12, 0.12)]
    [TestCase(0.11500000005, 0.12, 0.11, 0.12, 0.11, 0.12, 0.11, 0.12)]
    [TestCase(0.11499995, 0.12, 0.11, 0.12, 0.11, 0.11, 0.11, 0.11)]
    [TestCase(0.11499999995, 0.12, 0.11, 0.12, 0.11, 0.12, 0.11, 0.12)]
    [TestCase(-0.12500005, -0.13, -0.12, -0.12, -0.13, -0.13, -0.13, -0.13)]
    [TestCase(-0.12500000005, -0.13, -0.12, -0.12, -0.13, -0.13, -0.12, -0.12)]
    [TestCase(-0.12499995, -0.13, -0.12, -0.12, -0.13, -0.12, -0.12, -0.12)]
    [TestCase(-0.12499999995, -0.13, -0.12, -0.12, -0.13, -0.13, -0.12, -0.12)]
    [TestCase(-0.11500005, -0.12, -0.11, -0.11, -0.12, -0.12, -0.12, -0.12)]
    [TestCase(-0.11500000005, -0.12, -0.11, -0.11, -0.12, -0.12, -0.11, -0.12)]
    [TestCase(-0.11499995, -0.12, -0.11, -0.11, -0.12, -0.11, -0.11, -0.11)]
    [TestCase(-0.11499999995, -0.12, -0.11, -0.11, -0.12, -0.12, -0.11, -0.12)]
    public void Round_RoundingMode(
        double price,
        double up,
        double down,
        double ceiling,
        double floor,
        double halfUp,
        double halfDown,
        double halfEven)
    {
        Assert.Multiple(() =>
        {
            AssertNear(LogicA.RoundPrice(price, RoundingMode.Up), up);
            AssertNear(LogicA.RoundPrice(price, RoundingMode.Down), down);
            AssertNear(LogicA.RoundPrice(price, RoundingMode.Ceiling), ceiling);
            AssertNear(LogicA.RoundPrice(price, RoundingMode.Floor), floor);
            AssertNear(LogicA.RoundPrice(price, RoundingMode.HalfUp), halfUp);
            AssertNear(LogicA.RoundPrice(price, RoundingMode.HalfDown), halfDown);
            AssertNear(LogicA.RoundPrice(price, RoundingMode.HalfEven), halfEven);
        });
    }

    [Test]
    public void Unnecessary_RoundsOnlyRoundPrices()
    {
        AssertNear(LogicA.RoundPrice(0.12, RoundingMode.Unnecessary), 0.12);
        AssertNear(LogicA.RoundPrice(-0.12, RoundingMode.Unnecessary), -0.12);
        foreach (var price in new[] { 0.1234, -0.1234 })
        {
            var e = Assert.Throws<ArithmeticException>(() => LogicA.RoundPrice(price, RoundingMode.Unnecessary));
            Assert.That(e!.InnerException, Is.InstanceOf<JavaException>());
        }
    }

    [TestCase(42)]
    [TestCase(-1)]
    [TestCase(8)]
    public void UndefinedRoundingMode_ThrowsArgumentOutOfRange(int value)
    {
        var e = Assert.Throws<ArgumentOutOfRangeException>(() => LogicA.RoundPrice(0.12, (RoundingMode)value));
        Assert.That(e!.ParamName, Is.EqualTo("roundingMode"));
    }

    [Test]
    public void RoundingMode_HasJavaOrdinals()
    {
        var modes = new[]
        {
            RoundingMode.Up, RoundingMode.Down, RoundingMode.Ceiling, RoundingMode.Floor,
            RoundingMode.HalfUp, RoundingMode.HalfDown, RoundingMode.HalfEven, RoundingMode.Unnecessary,
        };
        Assert.Multiple(() =>
        {
            Assert.That(modes.Select(m => (int)m), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6, 7 }));
            Assert.That(typeof(RoundingMode).GetFields(BindingFlags.Public | BindingFlags.Static), Has.Length.EqualTo(8));
        });
    }

    [Test]
    public void EqualTexts_AreEqualWithEqualHashCodes()
    {
        var parsed = PriceIncrements.Parse("0.01");
        var fromIncrement = PriceIncrements.FromIncrement(0.01);
        var fromIncrements = PriceIncrements.FromIncrements(new[] { 0.01 });
        var equalsParsed = fromIncrement.Equals(parsed);
        Assert.Multiple(() =>
        {
            Assert.That(fromIncrement.Text, Is.EqualTo(parsed.Text));
            Assert.That(fromIncrements.Text, Is.EqualTo(parsed.Text));
            Assert.That(fromIncrement, Is.EqualTo(parsed));
            Assert.That(fromIncrements, Is.EqualTo(parsed));
            Assert.That(equalsParsed, Is.True);
            Assert.That(OperatorEquals(fromIncrement, parsed), Is.True);
            Assert.That(OperatorNotEquals(fromIncrement, parsed), Is.False);
            Assert.That(fromIncrement.GetHashCode(), Is.EqualTo(parsed.GetHashCode()));
            Assert.That(fromIncrements.GetHashCode(), Is.EqualTo(parsed.GetHashCode()));
            Assert.That(parsed.ToString(), Is.EqualTo("0.01"));
            Assert.That(OperatorNotEquals(parsed, LogicB), Is.True);
        });
    }

    [Test]
    public void Equals_HandlesNullAndOtherTypes()
    {
        PriceIncrements? none = null;
        object text = "0.01";
        var equalsNull = LogicA.Equals(none);
        var equalsString = LogicA.Equals(text);
        Assert.Multiple(() =>
        {
            Assert.That(equalsNull, Is.False);
            Assert.That(equalsString, Is.False);
            Assert.That(OperatorEquals(LogicA, none), Is.False);
            Assert.That(OperatorEquals(none, null), Is.True);
        });
    }

    [TestCase("abc")]
    [TestCase("0.01 1")]
    [TestCase("0.01 1; 0.02 2")]
    [TestCase("0.01 1;0.02")]
    [TestCase("-0.01")]
    [TestCase("0.01 1; 0.02 0.5; 0.03")]
    public void Parse_InvalidText_ThrowsArgumentException(string text) =>
        AssertJavaArgument(() => PriceIncrements.Parse(text));

    [Test]
    public void Parse_NulCharacter_IsRejectedNotTruncated() =>
        GlossaryTestUtil.AssertNulRejected(() => PriceIncrements.Parse("0.01\0 junk"), "text");

    [Test]
    public void FromIncrement_InvalidValues_ThrowArgumentException()
    {
        Assert.Multiple(() =>
        {
            AssertJavaArgument(() => PriceIncrements.FromIncrement(-0.01));
            AssertJavaArgument(() => PriceIncrements.FromIncrement(double.NaN));
            AssertJavaArgument(() => PriceIncrements.FromIncrement(double.PositiveInfinity));
        });
    }

    [Test]
    public void FromIncrements_InvalidSequences_ThrowArgumentException()
    {
        Assert.Multiple(() =>
        {
            AssertJavaArgument(() => PriceIncrements.FromIncrements(new[] { 0.01, 1.0 }));
            AssertJavaArgument(() => PriceIncrements.FromIncrements(new[] { 0.01, 2.0, 0.02, 1.0, 0.03 }));
            AssertJavaArgument(() => PriceIncrements.FromIncrements(new[] { 0.01, 1.0, 0.02, 1.0, 0.03 }));
        });
    }

    [Test]
    public void IncrementPrice_InvalidArguments_ThrowArgumentException()
    {
        Assert.Multiple(() =>
        {
            AssertJavaArgument(() => LogicA.IncrementPrice(0.12, 0));
            AssertJavaArgument(() => LogicA.IncrementPrice(0.12, 0, 1));
            AssertJavaArgument(() => LogicA.IncrementPrice(0.12, 1, -1));
            AssertJavaArgument(() => LogicA.IncrementPrice(0.12, 1, double.NaN));
        });
    }

    [Test]
    public void EmptyInputs_GiveEmpty()
    {
        var empty = PriceIncrements.Empty;
        Assert.Multiple(() =>
        {
            Assert.That(empty.Text, Is.Empty);
            Assert.That(empty.Increments, Is.EqualTo(new[] { 0.0 }));
            Assert.That(empty.GetPricePrecision(), Is.EqualTo(0));
            Assert.That(PriceIncrements.Parse(null), Is.EqualTo(empty));
            Assert.That(PriceIncrements.Parse(string.Empty), Is.EqualTo(empty));
            Assert.That(PriceIncrements.Parse("0"), Is.EqualTo(empty));
            Assert.That(PriceIncrements.FromIncrement(0), Is.EqualTo(empty));
            Assert.That(PriceIncrements.FromIncrements(null), Is.EqualTo(empty));
            Assert.That(PriceIncrements.FromIncrements(Array.Empty<double>()), Is.EqualTo(empty));
            Assert.That(PriceIncrements.Empty, Is.SameAs(empty));
        });
    }

    [Test]
    public void Increments_IsReadOnly()
    {
        var increments = LogicB.Increments;
        Assert.Multiple(() =>
        {
            Assert.That(increments, Is.SameAs(LogicB.Increments));
            Assert.Throws<NotSupportedException>(() => ((IList<double>)increments)[0] = 5);
            Assert.That(LogicB.Increments[0], Is.EqualTo(0.0001));
        });
    }

    [Test]
    public void SharedInstance_IsSafeFromSeveralThreads()
    {
        var pi = LogicB;
        var results = GlossaryTestUtil.RunConcurrently(
            8,
            () => (pi.Text, pi.Increments.Count, pi.GetHashCode(), pi.RoundPrice(7.123456, 1), pi.IncrementPrice(7.123456, -1)));
        Assert.That(results, Is.All.EqualTo((pi.Text, 3, pi.GetHashCode(), 7.13, 7.11)));
    }

    [Test]
    [Explicit]
    [Category("Measurement")]
    public void Measure_RoundPriceAndIncrementPriceThroughput()
    {
        const int warmUp = 20_000;
        const int calls = 200_000;
        var pi = LogicB;
        var sink = 0.0;
        for (var i = 0; i < warmUp; i++)
        {
            sink += pi.RoundPrice(7.123456 + i) + pi.IncrementPrice(7.123456 + i, 1);
        }

        var stopwatch = Stopwatch.StartNew();
        for (var i = 0; i < calls; i++)
        {
            sink += pi.RoundPrice(7.123456 + i);
        }

        Report("RoundPrice", calls, stopwatch.Elapsed);

        stopwatch.Restart();
        for (var i = 0; i < calls; i++)
        {
            sink += pi.IncrementPrice(7.123456 + i, 1);
        }

        Report("IncrementPrice", calls, stopwatch.Elapsed);
        Assert.That(double.IsNaN(sink), Is.False);
    }

    private static void Report(string name, int calls, TimeSpan elapsed) =>
        TestContext.Out.WriteLine(
            $"{name}: {calls / elapsed.TotalSeconds:N0} calls/s, {elapsed.TotalMilliseconds * 1e6 / calls:N0} ns/call ({calls} calls)");

    private static void AssertNear(double actual, double expected)
    {
        var tolerance = expected == 0 ? ZeroTolerance : Math.Abs(expected) * RelativeTolerance;
        Assert.That(actual, Is.EqualTo(expected).Within(tolerance));
    }

    // The operators are called through these methods, so the tests check the operators themselves.
    private static bool OperatorEquals(PriceIncrements? left, PriceIncrements? right) => left == right;

    private static bool OperatorNotEquals(PriceIncrements? left, PriceIncrements? right) => left != right;

    private static void AssertJavaArgument(TestDelegate action)
    {
        var e = Assert.Throws<ArgumentException>(action);
        Assert.That(e!.InnerException, Is.InstanceOf<JavaException>());
    }
}
