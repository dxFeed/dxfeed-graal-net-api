// <copyright file="TimeNanosTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Market;

[TestFixture]
public class TimeNanosTest
{
    // Nanoseconds with a nonzero nano part, negative, on a whole millisecond, and negative on a whole millisecond.
    // Expected time is the floor of nanos / 1e6 and the nano part is the non-negative remainder.
    private static readonly object[][] Cases =
    {
        new object[] { 1763380800123456789L, 1763380800123L, 456789 },
        new object[] { -1L, -1L, 999999 },
        new object[] { -1500001L, -2L, 499999 },
        new object[] { 1763380800123000000L, 1763380800123L, 0 },
        new object[] { -2000000L, -2L, 0 },
    };

    [TestCaseSource(nameof(Cases))]
    public void TradeBaseTimeNanosSetter(long nanos, long time, int nanoPart)
    {
        var trade = new Trade { TimeNanos = nanos };
        Assert.Multiple(() =>
        {
            Assert.That(trade.Time, Is.EqualTo(time));
            Assert.That(trade.TimeNanoPart, Is.EqualTo(nanoPart));
            Assert.That(trade.TimeNanos, Is.EqualTo(nanos));
        });
    }

    [TestCaseSource(nameof(Cases))]
    public void TimeAndSaleTimeNanosSetter(long nanos, long time, int nanoPart)
    {
        var tns = new TimeAndSale { TimeNanos = nanos };
        Assert.Multiple(() =>
        {
            Assert.That(tns.Time, Is.EqualTo(time));
            Assert.That(tns.TimeNanoPart, Is.EqualTo(nanoPart));
            Assert.That(tns.TimeNanos, Is.EqualTo(nanos));
        });
    }

    [TestCaseSource(nameof(Cases))]
    public void OptionSaleTimeNanosSetter(long nanos, long time, int nanoPart)
    {
        var sale = new OptionSale { TimeNanos = nanos };
        Assert.Multiple(() =>
        {
            Assert.That(sale.Time, Is.EqualTo(time));
            Assert.That(sale.TimeNanoPart, Is.EqualTo(nanoPart));
            Assert.That(sale.TimeNanos, Is.EqualTo(nanos));
        });
    }

    [TestCaseSource(nameof(Cases))]
    public void OrderBaseTimeNanosSetter(long nanos, long time, int nanoPart)
    {
        var order = new Order { TimeNanos = nanos };
        Assert.Multiple(() =>
        {
            Assert.That(order.Time, Is.EqualTo(time));
            Assert.That(order.TimeNanoPart, Is.EqualTo(nanoPart));
            Assert.That(order.TimeNanos, Is.EqualTo(nanos));
        });
    }
}
