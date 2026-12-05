// <copyright file="MarketMakerTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Market;

[TestFixture]
public class MarketMakerTest
{
    // 2026-11-30T12:00:01Z.
    private const long Time = 1796040001000L;

    [Test]
    public void TheExchangeAndTheMarketMakerArePackedIntoTheIndex()
    {
        var marketMaker = new MarketMaker("IBM") { ExchangeCode = 'Q', MarketMakerId = "NSDQ" };

        Assert.Multiple(() =>
        {
            // 'Q' in bits 47..32, "NSDQ" one byte per character in bits 31..0.
            Assert.That(marketMaker.Index, Is.EqualTo(0x51_4E534451L));
            Assert.That(marketMaker.ExchangeCode, Is.EqualTo('Q'));
            Assert.That(marketMaker.MarketMakerId, Is.EqualTo("NSDQ"));
        });

        marketMaker.Index = 0x42_00000031L;
        Assert.Multiple(() =>
        {
            Assert.That(marketMaker.ExchangeCode, Is.EqualTo('B'));
            Assert.That(marketMaker.MarketMakerId, Is.EqualTo("1"));
        });
    }

    [Test]
    public void ChangingOneFieldOfTheIndexKeepsTheOther()
    {
        var marketMaker = new MarketMaker { ExchangeCode = 'Q', MarketMakerId = "ABCD" };

        marketMaker.MarketMakerId = "Z";
        Assert.Multiple(() =>
        {
            Assert.That(marketMaker.ExchangeCode, Is.EqualTo('Q'));
            Assert.That(marketMaker.MarketMakerId, Is.EqualTo("Z"));
        });

        marketMaker.ExchangeCode = 'A';
        Assert.Multiple(() =>
        {
            Assert.That(marketMaker.ExchangeCode, Is.EqualTo('A'));
            Assert.That(marketMaker.MarketMakerId, Is.EqualTo("Z"));
        });
    }

    [Test]
    public void AnEmptyOrNullMarketMakerIsNull()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new MarketMaker().MarketMakerId, Is.Null);
            Assert.That(new MarketMaker { MarketMakerId = string.Empty }.MarketMakerId, Is.Null);
            Assert.That(new MarketMaker { MarketMakerId = "AB", ExchangeCode = 'Q' }.MarketMakerId, Is.EqualTo("AB"));
            Assert.That(new MarketMaker { MarketMakerId = "é" }.MarketMakerId, Is.EqualTo("é"));
        });
    }

    [Test]
    public void AMarketMakerThatCannotBeEncodedThrows()
    {
        var marketMaker = new MarketMaker();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => marketMaker.MarketMakerId = "ABCDEFGHI");
            Assert.Throws<ArgumentException>(() => marketMaker.MarketMakerId = "Я");
            Assert.Throws<ArgumentException>(() => marketMaker.Index = -1);
        });
        Assert.That(marketMaker.Index, Is.Zero);
    }

    [Test]
    public void TheTimeIsTheLastOfTheBidAndAskTimes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new MarketMaker { BidTime = Time, AskTime = Time - 1000 }.Time, Is.EqualTo(Time));
            Assert.That(new MarketMaker { BidTime = Time - 1000, AskTime = Time }.Time, Is.EqualTo(Time));
        });
    }

    [Test]
    public void ToStringShowsTheFields()
    {
        var marketMaker = new MarketMaker("IBM")
        {
            ExchangeCode = 'Q', MarketMakerId = "NSDQ", BidPrice = 10.5, BidSize = 100, BidCount = 3, AskCount = 4,
        };

        Assert.That(marketMaker.ToString(), Does.StartWith("MarketMaker{IBM, eventTime=")
            .And.Contains(", source=DEFAULT, eventFlags=0x0, index=0x514e534451, time=")
            .And.Contains(", exchange=Q, marketMaker='NSDQ', bidTime=")
            .And.Contains(", bidPrice=10.5, bidSize=100, bidCount=3, askTime=")
            .And.EndWith(", askPrice=NaN, askSize=NaN, askCount=4}"));
    }

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(MarketMaker)));

    [Test]
    public void PublishedMarketMakersAreReceivedWithAllTheirFields()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(MarketMaker));
        var received = new BlockingCollection<MarketMaker>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<MarketMaker>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM");

        var first = new MarketMaker("IBM")
        {
            ExchangeCode = 'Q', MarketMakerId = "NSDQ",
            BidTime = Time, BidPrice = 10.5, BidSize = 100, BidCount = 3,
            AskTime = Time + 1000, AskPrice = 10.75, AskSize = 200, AskCount = 4,
        };
        var second = new MarketMaker("IBM") { ExchangeCode = 'Q', MarketMakerId = "1", BidPrice = 10.25 };
        endpoint.GetPublisher().PublishEvents(first, second);

        var marketMakers = new Dictionary<string, MarketMaker>();
        while (marketMakers.Count < 2 && received.TryTake(out var marketMaker, TimeSpan.FromSeconds(10)))
        {
            marketMakers[marketMaker.MarketMakerId!] = marketMaker;
        }

        Assert.That(marketMakers.Keys, Is.EquivalentTo(new[] { "NSDQ", "1" }), "Not every event was received");
        var actual = marketMakers["NSDQ"];
        Assert.Multiple(() =>
        {
            Assert.That(actual.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(actual.Index, Is.EqualTo(first.Index));
            Assert.That(actual.ExchangeCode, Is.EqualTo('Q'));
            Assert.That(actual.BidTime, Is.EqualTo(first.BidTime));
            Assert.That(actual.BidPrice, Is.EqualTo(first.BidPrice));
            Assert.That(actual.BidSize, Is.EqualTo(first.BidSize));
            Assert.That(actual.BidCount, Is.EqualTo(first.BidCount));
            Assert.That(actual.AskTime, Is.EqualTo(first.AskTime));
            Assert.That(actual.AskPrice, Is.EqualTo(first.AskPrice));
            Assert.That(actual.AskSize, Is.EqualTo(first.AskSize));
            Assert.That(actual.AskCount, Is.EqualTo(first.AskCount));
            Assert.That(marketMakers["1"].BidPrice, Is.EqualTo(10.25));
        });
    }
}
