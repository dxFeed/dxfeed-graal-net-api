// <copyright file="NuamEventsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Tests.Events.Custom.NuamEvents;

namespace DxFeed.Graal.Net.Tests.Events.Custom;

[TestFixture]
public class NuamEventsTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void TheOrderTypeAndTheTimeInForceArePackedIntoTheNuamFlags()
    {
        var order = new NuamOrder
        {
            OrderType = NuamOrderType.MarketToLimit, TimeInForce = NuamTimeInForceType.GoodTilSession,
        };

        Assert.Multiple(() =>
        {
            // The order type in bits 3..0, the time in force in bits 7..4, as in Java.
            Assert.That(order.NuamFlags, Is.EqualTo((5 << 4) | 3));
            Assert.That(order.OrderType, Is.EqualTo(NuamOrderType.MarketToLimit));
            Assert.That(order.TimeInForce, Is.EqualTo(NuamTimeInForceType.GoodTilSession));
        });

        order.OrderType = NuamOrderType.Limit;
        Assert.Multiple(() =>
        {
            Assert.That(order.OrderType, Is.EqualTo(NuamOrderType.Limit));
            Assert.That(order.TimeInForce, Is.EqualTo(NuamTimeInForceType.GoodTilSession));
        });
    }

    [Test]
    public void EveryEnumValueSurvivesTheNuamFlags()
    {
        foreach (var orderType in typeof(NuamOrderType).GetEnumValues().Cast<NuamOrderType>())
        {
            foreach (var timeInForce in typeof(NuamTimeInForceType).GetEnumValues().Cast<NuamTimeInForceType>())
            {
                var order = new NuamOrder { OrderType = orderType, TimeInForce = timeInForce };
                Assert.That((order.OrderType, order.TimeInForce), Is.EqualTo((orderType, timeInForce)));
            }
        }
    }

    [Test]
    public void UnknownNuamFlagValuesAreUndefined()
    {
        // Every 4-bit value is read, as in Java: the ones without a constant are undefined.
        var order = new NuamOrder { NuamFlags = (15 << 4) | 15 };

        Assert.Multiple(() =>
        {
            Assert.That(order.OrderType, Is.EqualTo(NuamOrderType.Undefined));
            Assert.That(order.TimeInForce, Is.EqualTo(NuamTimeInForceType.Undefined));
        });
    }

    [Test]
    public void TheDefaultsAreTheOnesOfJava()
    {
        var order = new NuamOrder();
        var trade = new NuamTrade();
        var timeAndSale = new NuamTimeAndSale();

        Assert.Multiple(() =>
        {
            Assert.That(order.TriggerPrice, Is.NaN);
            Assert.That(order.OrderQuantity, Is.NaN);
            Assert.That(order.DisplayQuantity, Is.NaN);
            Assert.That(order.RefreshQuantity, Is.NaN);
            Assert.That(order.LeavesQuantity, Is.NaN);
            Assert.That(order.MatchedQuantity, Is.NaN);
            Assert.That(order.ClientOrderId, Is.Null);
            Assert.That(order.OrderType, Is.EqualTo(NuamOrderType.Undefined));
            Assert.That(order.TimeInForce, Is.EqualTo(NuamTimeInForceType.Undefined));
            Assert.That(trade.TradeStatTime, Is.Zero);
            Assert.That(trade.LastSignificantPrice, Is.NaN);
            Assert.That(trade.LastPriceForAll, Is.NaN);
            Assert.That(trade.NumberOfTrades, Is.Zero);
            Assert.That(trade.VWAP, Is.NaN);
            Assert.That(timeAndSale.MatchId, Is.Zero);
        });
    }

    [Test]
    public void TheNuamOrderToStringAppendsItsFieldsToTheOrderOnes()
    {
        var order = new NuamOrder("SQM")
        {
            EventSource = OrderSource.NUAM, MarketMaker = "MM", ActorId = 1, ParticipantId = 2, SubmitterId = 3,
            OnBehalfOfSubmitterId = 4, ClientOrderId = "c", CustomerAccount = "a", CustomerInfo = "i",
            ExchangeInfo = "hidden", TimeInForce = NuamTimeInForceType.Gtc, TimeInForceData = 5,
            TriggerOrderBookId = 13, TriggerPrice = 155.5, TriggerSessionType = 6, OrderType = NuamOrderType.Market,
            OrderQuantity = 100, DisplayQuantity = 20, RefreshQuantity = 40, LeavesQuantity = 50, MatchedQuantity = 10,
        };

        var text = order.ToString();

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.StartWith("NuamOrder{SQM, eventTime=").And.Contains(", source=NUAM, "));
            Assert.That(text, Does.EndWith(
                ", marketMaker='MM', actorId=1, participantId=2, submitterId=3, onBehalfOfSubmitterId=4, " +
                "clientOrderId='c', customerAccount='a', customerInfo='i', timeInForce=Gtc, timeInForceData=5, " +
                "triggerOrderBookId=13, triggerPrice=155.5, triggerSessionType=6, orderType=Market, " +
                "orderQuantity=100, displayQuantity=20, refreshQuantity=40, leavesQuantity=50, matchedQuantity=10}"));

            // As in Java, the exchange info is not printed: it may contain unprintable characters.
            Assert.That(text, Does.Not.Contain("hidden"));
        });
    }

    [Test]
    public void TheNuamTimeAndSaleToStringAppendsTheMatchIdToTheTimeAndSaleOnes()
    {
        var timeAndSale = new NuamTimeAndSale("SQM") { Price = 100, Buyer = "b", MatchId = 77 };
        var plain = new TimeAndSale("SQM") { Price = 100, Buyer = "b" };

        Assert.That(timeAndSale.ToString(), Is.EqualTo(
            "Nuam" + plain.ToString().TrimEnd('}') + ", matchId=77}"));
    }

    [Test]
    public void TheNuamTradeToStringAppendsItsFieldsToTheTradeOnes()
    {
        var trade = new NuamTrade("SQM")
        {
            Price = 10.5, LastSignificantPrice = 10.75, LastPriceForAll = 10.5, NumberOfTrades = 42, VWAP = 10.6,
        };
        var plain = new Trade("SQM") { Price = 10.5 };

        Assert.That(trade.ToString(), Is.EqualTo(
            "Nuam" + plain.ToString().TrimEnd('}') + ", tradeStatTime=0" +
            ", lastSignificantPrice=10.75, lastPriceForAll=10.5, numberOfTrades=42, vwap=10.6}"));
    }

    [Test]
    public void TheEndpointKnowsTheEventTypes() =>
        Assert.That(DXEndpoint.GetEventTypes(), Is.SupersetOf(new[]
        {
            typeof(NuamOrder), typeof(NuamTimeAndSale), typeof(NuamTrade),
        }));

    [Test]
    public void TheEventTypesHaveTheJavaInterfaces() =>
        Assert.Multiple(() =>
        {
            Assert.That(new NuamOrder(), Is.InstanceOf<IIndexedEvent>());
            Assert.That(new NuamTimeAndSale(), Is.InstanceOf<ITimeSeriesEvent>());
            Assert.That(new NuamTrade(), Is.InstanceOf<ILastingEvent>());
        });

    [Test]
    public void PublishedNuamOrdersAreReceivedWithAllTheirFields()
    {
        // As in Java, the NuamOrder record of the default scheme has no market maker, and its nanoseconds, count
        // and full order book fields are disabled; every Nuam field is in it.
        var expected = NewOrder();
        expected.TimeNanoPart = 0;
        expected.ActionTime = 0;
        expected.OrderId = 0;
        expected.AuxOrderId = 0;
        expected.ExecutedSize = double.NaN;
        expected.Count = 0;
        expected.TradeId = 0;
        expected.TradePrice = double.NaN;
        expected.TradeSize = double.NaN;
        expected.MarketMaker = null;

        var actual = PublishAndReceive(expected, new IndexedEventSubscriptionSymbol(Symbol, OrderSource.NUAM));

        AssertSameOrder(actual, expected);
    }

    [Test]
    public void PublishedNuamTimeAndSalesAreReceivedWithAllTheirFields()
    {
        // The nanoseconds, the buyer and the seller are not in the default scheme, as in Java.
        var expected = NewTimeAndSale();
        expected.TimeNanoPart = 0;
        expected.Buyer = null;
        expected.Seller = null;

        var actual = PublishAndReceive(expected, Symbol);

        AssertSameTimeAndSale(actual, expected);
    }

    [Test]
    public void PublishedNuamTradesAreReceivedWithAllTheirFields()
    {
        // The nanoseconds are not in the default scheme, as in Java.
        var expected = NewTrade();
        expected.TimeNanoPart = 0;

        var actual = PublishAndReceive(expected, Symbol);

        AssertSameTrade(actual, expected);
    }

    private static T PublishAndReceive<T>(T expected, object symbol)
        where T : IEventType
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(T));
        var received = new BlockingCollection<T>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<T>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols(symbol);

        endpoint.GetPublisher().PublishEvents(expected);

        Assert.That(received.TryTake(out var actual, Timeout), Is.True, "No event was received");
        return actual!;
    }
}
