// <copyright file="DaySessionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Schedules;

namespace DxFeed.Graal.Net.Tests.Schedules;

[TestFixture]
public class DaySessionTest
{
    private const int Friday = 20240105;

    private static readonly string TestIpf = Path.Combine(TestContext.CurrentContext.TestDirectory, "ipf.txt");

    [Test]
    public void DayBefore1970HasNegativeIdAndTimesAndRoundTripsById()
    {
        var schedule = Schedule.GetInstance(Aapl());
        var day = schedule.GetDayByYearMonthDay(19500103);
        var byId = schedule.GetDayById(day.DayId);

        Assert.Multiple(() =>
        {
            Assert.That(day.DayId, Is.Negative);
            Assert.That(day.StartTime, Is.Negative);
            Assert.That(day.EndTime, Is.Negative);
            Assert.That(day.Year, Is.EqualTo(1950));
            Assert.That(day.MonthOfYear, Is.EqualTo(1));
            Assert.That(day.DayOfMonth, Is.EqualTo(3));
            Assert.That(byId.YearMonthDay, Is.EqualTo(19500103));
            Assert.That(byId, Is.EqualTo(day));
            Assert.That(byId.GetHashCode(), Is.EqualTo(day.GetHashCode()));
            Assert.That(schedule.GetDayByTime(day.StartTime), Is.EqualTo(day));
        });
    }

    [Test]
    public void DayAndItsSessionsAreConsistent()
    {
        var schedule = Schedule.GetInstance(Aapl());
        var day = schedule.GetDayByYearMonthDay(Friday);
        var sessions = day.GetSessions().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(day.DayOfWeek, Is.EqualTo(5));
            Assert.That(day.IsTrading, Is.True);
            Assert.That(day.IsHoliday, Is.False);
            Assert.That(day.IsShortDay, Is.False);
            Assert.That(day.ToString(), Is.Not.Empty);
            Assert.That(sessions, Is.Not.Empty);
        });

        foreach (var session in sessions)
        {
            Assert.Multiple(() =>
            {
                Assert.That(session.Day, Is.EqualTo(day));
                Assert.That(session.Day.GetHashCode(), Is.EqualTo(day.GetHashCode()));
                Assert.That(session.EndTime, Is.GreaterThanOrEqualTo(session.StartTime));
                Assert.That(session.ToString(), Is.Not.Empty);
                Assert.That(day.ContainsTime(session.StartTime), Is.True);
            });
            if (session.IsEmpty)
            {
                continue;
            }

            Assert.Multiple(() =>
            {
                Assert.That(session.ContainsTime(session.StartTime), Is.True);
                Assert.That(day.GetSessionByTime(session.StartTime), Is.EqualTo(session));
                Assert.That(schedule.GetSessionByTime(session.StartTime), Is.EqualTo(session));
                Assert.That(schedule.GetSessionByTime(session.StartTime).GetHashCode(),
                    Is.EqualTo(session.GetHashCode()));
            });
        }
    }

    [Test]
    public void DayAndSessionFiltersFindTheMatchingNeighbours()
    {
        var schedule = Schedule.GetInstance(Aapl());
        var day = schedule.GetDayByYearMonthDay(Friday);
        var regular = day.GetFirstSession(SessionFilter.REGULAR);

        Assert.That(regular, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(regular!.Type, Is.EqualTo(SessionType.REGULAR));
            Assert.That(regular.IsTrading, Is.True);
            Assert.That(day.GetLastSession(SessionFilter.ANY), Is.Not.Null);
            Assert.That(regular.GetNextSession(SessionFilter.ANY)!.StartTime,
                Is.GreaterThanOrEqualTo(regular.EndTime));
            Assert.That(regular.GetPrevSession(SessionFilter.ANY)!.EndTime,
                Is.LessThanOrEqualTo(regular.StartTime));
            Assert.That(regular.TryGetNextSession(SessionFilter.REGULAR, out var next), Is.True);
            Assert.That(next.Day.DayId, Is.GreaterThan(day.DayId));
            Assert.That(day.GetNextDay(DayFilter.TRADING)!.DayId, Is.GreaterThan(day.DayId));
            Assert.That(day.GetPrevDay(DayFilter.MONDAY)!.DayOfWeek, Is.EqualTo(1));
            Assert.That(day.TryGetNextDay(DayFilter.WEEK_END, out var weekEnd), Is.True);
            Assert.That(weekEnd.DayOfWeek, Is.EqualTo(6));
            Assert.That(schedule.GetNearestSessionByTime(regular.StartTime, SessionFilter.REGULAR),
                Is.EqualTo(regular));
        });
    }

    [Test]
    public void EveryGetInstanceOverloadGivesANamedScheduleWithATimeZone()
    {
        var profile = Aapl();
        var venues = Schedule.GetTradingVenues(profile);
        var schedules = new[]
        {
            Schedule.GetInstance(profile),
            Schedule.GetInstance(profile.TradingHours),
            Schedule.GetInstance(profile, venues[0]),
        };

        foreach (var schedule in schedules)
        {
            Assert.Multiple(() =>
            {
                Assert.That(schedule.GetName(), Is.Not.Empty);
                Assert.That(schedule.GetTimeZone(), Is.Not.Empty);
            });
        }
    }

    [Test]
    public void GetInstanceWithAMalformedDefinitionThrowsAndLeavesNoPendingException()
    {
        Assert.Throws<JavaException>(() => Schedule.GetInstance("NoSuchDefinition(tz=Nowhere/Nowhere)"));
        Assert.DoesNotThrow(JavaExceptionHandle.ThrowIfJavaThreadExceptionExists);
    }

    private static InstrumentProfile Aapl() =>
        new InstrumentProfileReader().ReadFromFile(TestIpf)
            .Find(profile => profile.Symbol.Equals("AAPL", StringComparison.Ordinal))
        ?? throw new InvalidOperationException("AAPL is missing from the test IPF");
}
