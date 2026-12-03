// <copyright file="WatchdogTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the starvation watchdog of the consumer on a hand-driven clock.
/// </summary>
[TestFixture]
public class WatchdogTest
{
    private const long Ms = 1_000_000;

    private static NetTestWatchdog Watchdog() =>
        new(new NetTestWatchdogTimeouts(TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(600)));

    [Test]
    public void WithoutConnectionsThereIsNoVerdictHoweverLongTheWait()
    {
        var watchdog = Watchdog();
        Assert.Multiple(() =>
        {
            Assert.That(watchdog.Check(1 * Ms, 0, 0), Is.Null);
            Assert.That(watchdog.Check(1_000_000 * Ms, 0, 0), Is.Null);
            Assert.That(watchdog.Check(2_000_000 * Ms, 0, 1 * Ms), Is.Null);
        });
    }

    [Test]
    public void NoRecordAfterTheConnectionStarvesAtTheTimeoutAfterTheConnection()
    {
        var watchdog = Watchdog();
        Assert.Multiple(() =>
        {
            Assert.That(watchdog.Check(1000 * Ms, 2, 0), Is.Null, "the clock starts at the first connection");
            Assert.That(watchdog.Check(1599 * Ms, 2, 0), Is.Null);
            Assert.That(
                watchdog.Check(1600 * Ms, 2, 0),
                Is.EqualTo("no records for 600 ms after the connection, with 2 open connections"));
        });
    }

    [Test]
    public void RecordsThatStopStarveAtTheTimeoutAfterTheLastRecord()
    {
        var watchdog = Watchdog();
        Assert.Multiple(() =>
        {
            Assert.That(watchdog.Check(1000 * Ms, 1, 0), Is.Null);
            Assert.That(watchdog.Check(1100 * Ms, 1, 1050 * Ms), Is.Null);
            Assert.That(watchdog.Check(1349 * Ms, 1, 1050 * Ms), Is.Null);
            Assert.That(
                watchdog.Check(1350 * Ms, 1, 1050 * Ms),
                Is.EqualTo("no records for 300 ms after the last record, with 1 open connections"));
        });
    }

    [Test]
    public void LosingTheConnectionsResetsTheClockOfTheConnection()
    {
        var watchdog = Watchdog();
        Assert.Multiple(() =>
        {
            Assert.That(watchdog.Check(1000 * Ms, 1, 0), Is.Null);
            Assert.That(watchdog.Check(1500 * Ms, 0, 0), Is.Null);
            Assert.That(watchdog.Check(2000 * Ms, 1, 0), Is.Null, "a new connection starts the clock again");
            Assert.That(watchdog.Check(2599 * Ms, 1, 0), Is.Null);
            Assert.That(watchdog.Check(2600 * Ms, 1, 0), Is.Not.Null);
        });
    }

    [Test]
    public void AReconnectionAfterTheLastRecordCountsFromTheReconnection()
    {
        var watchdog = Watchdog();
        Assert.Multiple(() =>
        {
            Assert.That(watchdog.Check(1000 * Ms, 1, 1000 * Ms), Is.Null);
            Assert.That(watchdog.Check(1200 * Ms, 0, 1000 * Ms), Is.Null);
            Assert.That(watchdog.Check(5000 * Ms, 1, 1000 * Ms), Is.Null, "the last record is older than the timeout");
            Assert.That(watchdog.Check(5299 * Ms, 1, 1000 * Ms), Is.Null);
            Assert.That(watchdog.Check(5300 * Ms, 1, 1000 * Ms), Is.Not.Null);
        });
    }

    [TestCase(null, 30_000, 60_000)]
    [TestCase("", 30_000, 60_000)]
    [TestCase("1500,2500", 1500, 2500)]
    [TestCase(" 1 , 2 ", 1, 2)]
    [TestCase("1", 30_000, 60_000)]
    [TestCase("1,2,3", 30_000, 60_000)]
    [TestCase("-1,2", 30_000, 60_000)]
    [TestCase("a,b", 30_000, 60_000)]
    public void TheVariableGivesTheTimeoutsOrTheDefaults(string? value, long afterRecordMs, long afterConnectMs)
    {
        var timeouts = NetTestWatchdogTimeouts.FromVariable(value);
        Assert.Multiple(() =>
        {
            Assert.That(timeouts.AfterRecord, Is.EqualTo(TimeSpan.FromMilliseconds(afterRecordMs)));
            Assert.That(timeouts.AfterConnect, Is.EqualTo(TimeSpan.FromMilliseconds(afterConnectMs)));
        });
    }
}

#endif
