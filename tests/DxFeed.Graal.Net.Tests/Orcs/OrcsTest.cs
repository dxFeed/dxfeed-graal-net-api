// <copyright file="OrcsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Orcs;

namespace DxFeed.Graal.Net.Tests.Orcs;

/// <summary>
/// Offline checks of the order book service calls; requests to a live service are out of reach here.
/// </summary>
[TestFixture]
public class OrcsTest
{
    private static readonly TimeSpan GapBound = TimeSpan.FromHours(1);

    [Test]
    public void CheckerAcceptsABookWhereBidsAreBelowAsks() =>
        Assert.That(PriceLevelChecker.Validate(Book(bid: 100, ask: 101), GapBound, false), Is.True);

    [Test]
    public void CheckerRejectsAGapLongerThanTheBoundWithoutThrowing()
    {
        var book = Book(bid: 100, ask: 101, gap: TimeSpan.FromHours(2));

        Assert.That(PriceLevelChecker.Validate(book, GapBound, false), Is.False);
        Assert.DoesNotThrow(JavaExceptionHandle.ThrowIfJavaThreadExceptionExists);
    }

    [Test]
    public void CheckerAcceptsAnEmptyList() =>
        Assert.That(PriceLevelChecker.Validate(new List<Order>(), GapBound, false), Is.True);

    [Test]
    public void ServiceIsCreatedAndClosedWithoutARequest()
    {
        using var service = new PriceLevelService($"127.0.0.1:{TestNetwork.GetFreePort()}");
        Assert.DoesNotThrow(service.Close);
    }

    private static List<Order> Book(double bid, double ask, TimeSpan gap = default)
    {
        var time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return new List<Order>
        {
            new("AAPL") { Index = 1, OrderSide = Side.Buy, Price = bid, Size = 10, Time = time },
            new("AAPL")
            {
                Index = 2, OrderSide = Side.Sell, Price = ask, Size = 10, Time = time + (long)gap.TotalMilliseconds,
            },
        };
    }
}
