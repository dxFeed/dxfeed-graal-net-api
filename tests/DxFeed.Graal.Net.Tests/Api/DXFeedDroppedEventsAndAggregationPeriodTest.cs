// <copyright file="DXFeedDroppedEventsAndAggregationPeriodTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// The dropped events counter and the aggregation period info of <see cref="DXFeedSubscription"/>,
/// and the requested aggregation period of <see cref="DXEndpoint"/>.
/// </summary>
[TestFixture]
public class DXFeedDroppedEventsAndAggregationPeriodTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void NewSubscriptionHasNoDroppedEventsAndUnknownAggregationPeriodInfo()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A");

        Assert.Multiple(() =>
        {
            Assert.That(sub.GetTotalDroppedEvents(), Is.Zero);
            Assert.That(sub.TotalDroppedEvents, Is.Zero);
            Assert.That(sub.GetAggregationPeriodInfo(), Is.EqualTo(TimePeriodInfo.Unknown));
        });
    }

    [Test]
    public void DetachedSubscriptionHasNoDroppedEventsAndUnknownAggregationPeriodInfo()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));

        Assert.Multiple(() =>
        {
            Assert.That(sub.GetTotalDroppedEvents(), Is.Zero);
            Assert.That(sub.GetAggregationPeriodInfo().IsUnknown, Is.True);
        });
    }

    [Test]
    public void SubscriptionThatReceivedAllEventsHasNoDroppedEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var received = new CountdownEvent(3);
        sub.AddEventListener(events =>
        {
            foreach (var unused in events)
            {
                if (received.CurrentCount > 0)
                {
                    received.Signal();
                }
            }
        });
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(
            new TimeAndSale("A") { Price = 1 },
            new TimeAndSale("A") { Price = 2 },
            new TimeAndSale("A") { Price = 3 });

        Assert.That(received.Wait(Timeout), Is.True, "The subscription has not received the events");
        Assert.Multiple(() =>
        {
            Assert.That(sub.GetTotalDroppedEvents(), Is.Zero);
            Assert.That(sub.GetAggregationPeriodInfo(), Is.EqualTo(new TimePeriodInfo(TimeSpan.Zero, TimeSpan.Zero)));
        });
    }

    [Test]
    public void AggregationPeriodInfoOfSubscriptionShowsItsAggregationPeriodAfterEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AggregationPeriod = TimeSpan.FromMilliseconds(100);
        using var received = new ManualResetEventSlim();
        sub.AddEventListener(_ => received.Set());
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 1 });

        Assert.That(received.Wait(Timeout), Is.True, "The subscription has not received the events");
        var period = TimeSpan.FromMilliseconds(100);
        Assert.That(sub.GetAggregationPeriodInfo(), Is.EqualTo(new TimePeriodInfo(period, period)));
    }

    [Test]
    public void EndpointRequestsNoAggregationPeriodByDefault()
    {
        using var endpoint = DXEndpoint.Create(Feed);

        Assert.That(endpoint.GetRequestedAggregationPeriod(), Is.Null);
    }

    [TestCase(0)]
    [TestCase(500)]
    [TestCase(1000)]
    [TestCase(86_400_000)]
    public void EndpointReturnsTheRequestedAggregationPeriod(long millis)
    {
        using var endpoint = DXEndpoint.Create(Feed);
        var period = TimeSpan.FromMilliseconds(millis);

        endpoint.SetRequestedAggregationPeriod(period);

        Assert.That(endpoint.GetRequestedAggregationPeriod(), Is.EqualTo(period));
    }

    [TestCase(1, 1)]
    [TestCase(15_000, 2)]
    [TestCase(10_000, 1)]
    public void EndpointRoundsAFractionOfAMillisecondUp(long ticks, long expectedMillis)
    {
        using var endpoint = DXEndpoint.Create(Feed);

        endpoint.SetRequestedAggregationPeriod(TimeSpan.FromTicks(ticks));

        Assert.That(endpoint.GetRequestedAggregationPeriod(), Is.EqualTo(TimeSpan.FromMilliseconds(expectedMillis)));
    }

    [Test]
    public void EndpointClearsTheRequestedAggregationPeriodWithNull()
    {
        using var endpoint = DXEndpoint.Create(Feed);
        endpoint.SetRequestedAggregationPeriod(TimeSpan.FromSeconds(1));

        endpoint.SetRequestedAggregationPeriod(null);

        Assert.That(endpoint.GetRequestedAggregationPeriod(), Is.Null);
    }

    [Test]
    public void EndpointTakesTheRequestedAggregationPeriodFromTheProperty()
    {
        using var endpoint = DXEndpoint.NewBuilder()
            .WithRole(Feed)
            .WithProperty(DXEndpoint.DXFeedRequestedAggregationPeriodProperty, "0.5s")
            .Build();

        Assert.That(endpoint.GetRequestedAggregationPeriod(), Is.EqualTo(TimeSpan.FromMilliseconds(500)));
    }

    [Test]
    public void EndpointRejectsANegativeOrTooLongRequestedAggregationPeriod()
    {
        using var endpoint = DXEndpoint.Create(Feed);
        endpoint.SetRequestedAggregationPeriod(TimeSpan.FromSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => endpoint.SetRequestedAggregationPeriod(TimeSpan.FromMilliseconds(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => endpoint.SetRequestedAggregationPeriod(TimeSpan.FromDays(1) + TimeSpan.FromMilliseconds(1)));
            Assert.That(endpoint.GetRequestedAggregationPeriod(), Is.EqualTo(TimeSpan.FromSeconds(1)));
        });
    }

    [Test]
    public void LocalEndpointHasUnknownAggregationPeriodInfo()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);

        Assert.That(endpoint.GetAggregationPeriodInfo(), Is.EqualTo(TimePeriodInfo.Unknown));
    }

    [Test]
    public void NotConnectedFeedEndpointHasUnknownAggregationPeriodInfo()
    {
        using var endpoint = DXEndpoint.Create(Feed);

        Assert.That(endpoint.GetAggregationPeriodInfo().IsUnknown, Is.True);
    }

    [Test]
    public void PropertyNamesMatchTheJavaApi()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DXEndpoint.DXFeedRequestedAggregationPeriodProperty, Is.EqualTo("dxfeed.requestedAggregationPeriod"));
            Assert.That(DXEndpoint.DXFeedStripeProperty, Is.EqualTo("dxfeed.stripe"));
            Assert.That(DXEndpoint.DXFeedStickySubscriptionProperty, Is.EqualTo("dxfeed.stickySubscriptionPeriod"));
        });
    }

    [Test]
    public void TimePeriodInfoComparesAndConvertsBounds()
    {
        var info = new TimePeriodInfo(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(info.Min, Is.EqualTo(TimeSpan.FromMilliseconds(100)));
            Assert.That(info.Max, Is.EqualTo(TimeSpan.FromSeconds(1)));
            Assert.That(info.IsUnknown, Is.False);
#pragma warning disable NUnit2010 // The operators are under test: Is.EqualTo would call Equals instead.
            Assert.That(info == new TimePeriodInfo(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1)), Is.True);
            Assert.That(info != TimePeriodInfo.Unknown, Is.True);
#pragma warning restore NUnit2010
            Assert.That(info.GetHashCode(), Is.EqualTo(new TimePeriodInfo(info.Min, info.Max).GetHashCode()));
            Assert.That(TimePeriodInfo.Unknown.IsUnknown, Is.True);
            Assert.That(new TimePeriodInfo(null, TimeSpan.Zero).IsUnknown, Is.False);
        });
    }

    [Test]
    public void TimePeriodInfoFromNativeMillisMapsEachBoundSeparately()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                TimePeriodInfo.FromMillis(100, 2000),
                Is.EqualTo(new TimePeriodInfo(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(2))));
            Assert.That(TimePeriodInfo.FromMillis(-1, 2000), Is.EqualTo(new TimePeriodInfo(null, TimeSpan.FromSeconds(2))));
            Assert.That(TimePeriodInfo.FromMillis(100, -1), Is.EqualTo(new TimePeriodInfo(TimeSpan.FromMilliseconds(100), null)));
            Assert.That(TimePeriodInfo.FromMillis(-1, -1), Is.EqualTo(TimePeriodInfo.Unknown));
            Assert.That(TimePeriodInfo.FromMillis(0, long.MaxValue).Max, Is.EqualTo(TimeSpan.MaxValue));
        });
    }
}
