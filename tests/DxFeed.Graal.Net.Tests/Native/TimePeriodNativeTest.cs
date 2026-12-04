// <copyright file="TimePeriodNativeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Utils;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class TimePeriodNativeTest
{
    [Test]
    public void ZeroAndUnlimitedHaveTheirValues() =>
        Assert.Multiple(() =>
        {
            Assert.That(TimePeriodNative.Zero().GetTime(), Is.Zero);
            Assert.That(TimePeriodNative.Zero().GetNanos(), Is.Zero);
            Assert.That(TimePeriodNative.Unlimited().GetTime(), Is.EqualTo(long.MaxValue));
        });

    [Test]
    public void ValueOfNumberAndValueOfStringAgree()
    {
        var byNumber = TimePeriodNative.ValueOf(1500L);
        var byString = TimePeriodNative.ValueOf("1.5s");

        Assert.Multiple(() =>
        {
            Assert.That(byNumber.GetTime(), Is.EqualTo(1500L));
            Assert.That(byString.GetTime(), Is.EqualTo(1500L));
            Assert.That(byString.GetSeconds(), Is.EqualTo(byNumber.GetSeconds()));
            Assert.That(byString.GetNanos(), Is.EqualTo(1_500_000_000L));
        });
    }

    [Test]
    public void NegativePeriodThrowsAndLeavesNoPendingException()
    {
        Assert.Throws<JavaException>(() => TimePeriodNative.ValueOf(-1500L));
        Assert.DoesNotThrow(JavaExceptionHandle.ThrowIfJavaThreadExceptionExists);
    }
}
