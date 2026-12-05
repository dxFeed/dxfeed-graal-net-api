// <copyright file="OrderImbalanceTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Market;

[TestFixture]
public class OrderImbalanceTest
{
    // 2026-11-30T12:00:01.123Z.
    private const long Time = 1796040001123L;

    [Test]
    public void TheSideAndTheAuctionTypeArePackedIntoTheFlags()
    {
        var imbalance = new OrderImbalance { ImbalanceSide = ImbalanceSide.Sell, AuctionType = AuctionType.Reopening };

        Assert.Multiple(() =>
        {
            // The side in bits 2..0, the auction type in bits 5..3, as in Java.
            Assert.That(imbalance.Flags, Is.EqualTo((3 << 3) | 2));
            Assert.That(imbalance.ImbalanceSide, Is.EqualTo(ImbalanceSide.Sell));
            Assert.That(imbalance.AuctionType, Is.EqualTo(AuctionType.Reopening));
        });

        imbalance.ImbalanceSide = ImbalanceSide.Paused;
        Assert.Multiple(() =>
        {
            Assert.That(imbalance.ImbalanceSide, Is.EqualTo(ImbalanceSide.Paused));
            Assert.That(imbalance.AuctionType, Is.EqualTo(AuctionType.Reopening));
        });
    }

    [Test]
    public void EveryEnumValueSurvivesTheFlags()
    {
        var sides = new[]
        {
            ImbalanceSide.Undefined, ImbalanceSide.Buy, ImbalanceSide.Sell, ImbalanceSide.NoImbalance,
            ImbalanceSide.InsufficientOrders, ImbalanceSide.Paused,
        };
        var auctionTypes = new[]
        {
            AuctionType.Undefined, AuctionType.Opening, AuctionType.Closing, AuctionType.Reopening, AuctionType.Other,
        };
        foreach (var side in sides)
        {
            foreach (var auctionType in auctionTypes)
            {
                var imbalance = new OrderImbalance { ImbalanceSide = side, AuctionType = auctionType };
                Assert.That((imbalance.ImbalanceSide, imbalance.AuctionType), Is.EqualTo((side, auctionType)));
            }
        }
    }

    [Test]
    public void UnknownFlagValuesAreUndefined()
    {
        var imbalance = new OrderImbalance { Flags = (7 << 3) | 7 };

        Assert.Multiple(() =>
        {
            Assert.That(imbalance.ImbalanceSide, Is.EqualTo(ImbalanceSide.Undefined));
            Assert.That(imbalance.AuctionType, Is.EqualTo(AuctionType.Undefined));
        });
    }

    [Test]
    public void TheTimeAndTheSequenceArePackedIntoTheTimeSequence()
    {
        var imbalance = new OrderImbalance { Time = Time, Sequence = 5 };

        Assert.Multiple(() =>
        {
            Assert.That(imbalance.Time, Is.EqualTo(Time));
            Assert.That(imbalance.Sequence, Is.EqualTo(5));
            Assert.That(imbalance.TimeSequence, Is.EqualTo((1796040001L << 32) | (123L << 22) | 5));
            Assert.Throws<ArgumentException>(() => imbalance.Sequence = OrderImbalance.MaxSequence + 1);
            Assert.Throws<ArgumentException>(() => imbalance.Sequence = -1);
        });
    }

    [Test]
    public void TheSourceIsDefaultAndCannotBeNull()
    {
        var imbalance = new OrderImbalance();

        Assert.Multiple(() =>
        {
            Assert.That(imbalance.EventSource, Is.SameAs(OrderSource.DEFAULT));
            Assert.Throws<ArgumentNullException>(() => imbalance.EventSource = null!);
            Assert.That(imbalance.RefPrice, Is.NaN);
            Assert.That(imbalance.FarPrice, Is.NaN);
        });
    }

    [Test]
    public void ToStringShowsTheFields()
    {
        var imbalance = new OrderImbalance("IBM")
        {
            EventSource = OrderSource.NTV, Sequence = 3, RefPrice = 10.5, PairedSize = 100, ImbalanceSize = 20,
            NearPrice = 10.25, ImbalanceSide = ImbalanceSide.Buy, AuctionType = AuctionType.Closing,
        };

        Assert.That(imbalance.ToString(), Does.StartWith("OrderImbalance{IBM, eventTime=")
            .And.Contains(", source=NTV, time=")
            .And.EndWith(", sequence=3, refPrice=10.5, pairedSize=100, imbalanceSize=20, nearPrice=10.25, " +
                         "farPrice=NaN, imbalanceSide=Buy, auctionType=Closing}"));
    }

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(OrderImbalance)));

    [Test]
    public void PublishedOrderImbalancesAreReceivedWithAllTheirFields()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(OrderImbalance));
        var received = new BlockingCollection<OrderImbalance>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<OrderImbalance>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM");

        var expected = new OrderImbalance("IBM")
        {
            EventSource = OrderSource.NTV, Time = Time, Sequence = 7,
            RefPrice = 10.5, PairedSize = 100, ImbalanceSize = 20, NearPrice = 10.25, FarPrice = 10.75,
            ImbalanceSide = ImbalanceSide.Sell, AuctionType = AuctionType.Opening,
        };
        endpoint.GetPublisher().PublishEvents(expected);

        Assert.That(received.TryTake(out var actual, TimeSpan.FromSeconds(10)), Is.True, "No event was received");
        Assert.Multiple(() =>
        {
            Assert.That(actual!.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(actual.EventSource, Is.SameAs(OrderSource.NTV));
            Assert.That(actual.TimeSequence, Is.EqualTo(expected.TimeSequence));
            Assert.That(actual.RefPrice, Is.EqualTo(expected.RefPrice));
            Assert.That(actual.PairedSize, Is.EqualTo(expected.PairedSize));
            Assert.That(actual.ImbalanceSize, Is.EqualTo(expected.ImbalanceSize));
            Assert.That(actual.NearPrice, Is.EqualTo(expected.NearPrice));
            Assert.That(actual.FarPrice, Is.EqualTo(expected.FarPrice));
            Assert.That(actual.ImbalanceSide, Is.EqualTo(ImbalanceSide.Sell));
            Assert.That(actual.AuctionType, Is.EqualTo(AuctionType.Opening));
        });
    }
}
