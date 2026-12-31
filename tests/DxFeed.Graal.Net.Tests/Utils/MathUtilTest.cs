// <copyright file="MathUtilTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Utils;

[TestFixture]
public class MathUtilTest
{
    [TestCase(5, 5)]
    [TestCase(-5, 5)]
    [TestCase(int.MinValue, int.MinValue)]
    public void AbsDoesNotThrow(int value, int expected) =>
        Assert.That(MathUtil.Abs(value), Is.EqualTo(expected));

    [TestCase(7, 3, 2)]
    [TestCase(-7, 3, -3)]
    [TestCase(-6, 3, -2)]
    [TestCase(7, -3, -2)]
    [TestCase(-7, -3, 3)]
    public void DivLeavesANonNegativeRemainder(int a, int b, int expected)
    {
        Assert.Multiple(() =>
        {
            Assert.That(MathUtil.Div(a, b), Is.EqualTo(expected));
            Assert.That(a - (expected * b), Is.InRange(0, Math.Abs(b) - 1));
        });
    }

    [TestCase(7, 3, 2, 1)]
    [TestCase(-7, 3, -3, 2)]
    [TestCase(-6, 3, -2, 0)]
    [TestCase(7, -3, -3, -2)]
    [TestCase(-7, -3, 2, -1)]
    public void FloorDivRoundsDown(long x, long y, long quotient, long modulus)
    {
        Assert.Multiple(() =>
        {
            Assert.That(MathUtil.FloorDiv(x, y), Is.EqualTo(quotient));
            Assert.That(MathUtil.FloorMod(x, y), Is.EqualTo(modulus));
        });
    }

    [TestCase(1L, true)]
    [TestCase(1L << 62, true)]
    [TestCase(3L, false)]
    [TestCase(0L, false)]
    [TestCase(long.MinValue, false)]
    public void IsPowerOfTwo(long value, bool expected) =>
        Assert.That(MathUtil.IsPowerOfTwo(value), Is.EqualTo(expected));

    [TestCase(1u, 1u)]
    [TestCase(3u, 4u)]
    [TestCase(64u, 64u)]
    [TestCase(65u, 128u)]
    [TestCase(0u, 0u)]
    [TestCase(uint.MaxValue, 0u)]
    public void RoundUpToPowerOf2(uint value, uint expected) =>
        Assert.That(MathUtil.RoundUpToPowerOf2(value), Is.EqualTo(expected));

    [Test]
    public void OnlyMinusZeroIsNegativeZero()
    {
        Assert.Multiple(() =>
        {
            Assert.That(MathUtil.IsNegativeZero(-0.0), Is.True);
            Assert.That(MathUtil.IsNegativeZero(0.0), Is.False);
            Assert.That(MathUtil.IsNegativeZero(-double.Epsilon), Is.False);
        });
    }
}
