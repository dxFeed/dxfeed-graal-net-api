// <copyright file="TimeUtilTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Utils;

[TestFixture]
public class TimeUtilTest
{
    [TestCase(0L, 0, 0)]
    [TestCase(1_999L, 1, 999)]
    [TestCase(-1L, -1, 999)]
    [TestCase(-1_000L, -1, 0)]
    [TestCase(-1_001L, -2, 999)]
    public void SecondsAndMillisMakeUpTheTime(long time, int seconds, int millis)
    {
        Assert.Multiple(() =>
        {
            Assert.That(TimeUtil.GetSecondsFromTime(time), Is.EqualTo(seconds));
            Assert.That(TimeUtil.GetMillisFromTime(time), Is.EqualTo(millis));
            Assert.That((seconds * TimeUtil.Second) + millis, Is.EqualTo(time));
        });
    }

    [Test]
    public void SecondsAreClampedToTheRangeOfInt()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TimeUtil.GetSecondsFromTime(long.MaxValue), Is.EqualTo(int.MaxValue));
            Assert.That(TimeUtil.GetSecondsFromTime(long.MinValue), Is.EqualTo(int.MinValue));
        });
    }

    [Test]
    public void TheUnitsAreInMilliseconds()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TimeSpan.FromMilliseconds(TimeUtil.Second), Is.EqualTo(TimeSpan.FromSeconds(1)));
            Assert.That(TimeSpan.FromMilliseconds(TimeUtil.Minute), Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(TimeSpan.FromMilliseconds(TimeUtil.Hour), Is.EqualTo(TimeSpan.FromHours(1)));
            Assert.That(TimeSpan.FromMilliseconds(TimeUtil.Day), Is.EqualTo(TimeSpan.FromDays(1)));
        });
    }
}
