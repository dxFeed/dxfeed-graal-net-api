// <copyright file="JavaHandleTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Schedules;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class JavaHandleTest
{
    private static readonly string TestIpf = Path.Combine(TestContext.CurrentContext.TestDirectory, "ipf.txt");

    [Test]
    public void EqualsHashCodeAndToStringFollowTheJavaObject()
    {
        var (first, second) = TwoTradingHours();
        using var a = ScheduleHandle.GetInstance(first);
        using var sameAsA = ScheduleHandle.GetInstance(first);
        using var b = ScheduleHandle.GetInstance(second);

        Assert.Multiple(() =>
        {
            Assert.That(a, Is.EqualTo(sameAsA));
            Assert.That(a, Is.Not.EqualTo(b));
            Assert.That(a, Is.Not.EqualTo(new object()));
            Assert.That(a.GetHashCode(), Is.EqualTo(sameAsA.GetHashCode()));
            Assert.That(a.GetHashCode(), Is.Not.EqualTo(b.GetHashCode()));
            Assert.That(a.ToString(), Is.Not.Empty);
            Assert.That(a.ToString(), Is.EqualTo(sameAsA.ToString()));
        });
    }

    [Test]
    public void StringOfAnOldCallIsReleasedThroughV4()
    {
        var (first, _) = TwoTradingHours();
        using var schedule = ScheduleHandle.GetInstance(first);
        var name = schedule.GetName();

        for (var i = 0; i < 1000; ++i)
        {
            Assert.That(schedule.GetName(), Is.EqualTo(name));
        }
    }

    [Test]
    public void AJavaExceptionStillThrowsJavaException()
    {
        var exception = Assert.Throws<JavaException>(() => ScheduleHandle.GetInstance("not a schedule"));
        Assert.Multiple(() =>
        {
            Assert.That(exception!.JavaClassName, Is.Not.Null.And.Not.Empty);
            Assert.That(exception.JavaStackTrace, Is.Not.Null.And.Not.Empty);
        });

        // The exception was taken: no stale exception is left on the thread.
        Assert.DoesNotThrow(JavaExceptionHandle.ThrowIfJavaThreadExceptionExists);
    }

    private static (string First, string Second) TwoTradingHours()
    {
        var hours = new InstrumentProfileReader().ReadFromFile(TestIpf)
            .Select(profile => profile.TradingHours)
            .Where(tradingHours => !string.IsNullOrEmpty(tradingHours))
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToList();
        Assert.That(hours, Has.Count.EqualTo(2), "The test IPF must have two distinct trading hours");
        return (hours[0], hours[1]);
    }
}
