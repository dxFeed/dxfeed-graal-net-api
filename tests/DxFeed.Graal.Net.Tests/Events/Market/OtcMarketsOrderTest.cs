// <copyright file="OtcMarketsOrderTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Market;

[TestFixture]
public class OtcMarketsOrderTest
{
    [Test]
    public void ToStringPrintsTheFlagsOfTheOrder()
    {
        var order = new OtcMarketsOrder("AAPL")
        {
            MarketMaker = "NITE", QuoteAccessPayment = -30, IsOpen = true, IsUnsolicited = false,
            OtcMarketsPriceType = OtcMarketsPriceType.Actual, IsSaturated = true, IsAutoExecution = false,
            IsNmsConditional = true,
        };

        Assert.That(order.ToString(), Does.StartWith("OtcMarketsOrder{AAPL, ").And.EndWith(
            ", marketMaker='NITE', QAP=-30, open=True, unsolicited=False, priceType=Actual, saturated=True, " +
            "autoEx=False, NMS=True}"));
    }

    [Test]
    public void ToStringPrintsTheClearedFlags()
    {
        var order = new OtcMarketsOrder("AAPL")
        {
            IsUnsolicited = true, IsAutoExecution = true,
        };

        Assert.That(order.ToString(), Does.EndWith(
            ", open=False, unsolicited=True, priceType=Unpriced, saturated=False, autoEx=True, NMS=False}"));
    }
}
