// <copyright file="DXFeedSubscriptionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXFeedSubscriptionTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void FeedSubscriptionForOneTypeReceivesItsEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));

        var types = ReceiveTypes(endpoint, sub, 1);

        Assert.That(types, Is.EquivalentTo(new[] { typeof(Quote) }));
    }

    [Test]
    public void FeedSubscriptionForSeveralTypesReceivesEachType()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote), typeof(Trade));

        var types = ReceiveTypes(endpoint, sub, 2);

        Assert.That(types, Is.EquivalentTo(new[] { typeof(Quote), typeof(Trade) }));
    }

    [Test]
    public void DetachedSubscriptionsForOneTypeAndForSeveralTypesReceiveTheirEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var one = new DXFeedSubscription(typeof(Quote));
        using var several = new DXFeedSubscription(typeof(Quote), typeof(Trade));
        endpoint.GetFeed().AttachSubscription(one);
        endpoint.GetFeed().AttachSubscription(several);

        var oneTypes = new ConcurrentQueue<Type>();
        var oneReceived = new CountdownEvent(1);
        one.AddEventListener(events => Record(events, oneTypes, oneReceived));
        one.AddSymbols("A");

        var severalTypes = ReceiveTypes(endpoint, several, 2);
        Assert.That(oneReceived.Wait(Timeout), Is.True, "The subscription has not received the events");

        Assert.Multiple(() =>
        {
            Assert.That(oneTypes, Is.EquivalentTo(new[] { typeof(Quote) }));
            Assert.That(severalTypes, Is.EquivalentTo(new[] { typeof(Quote), typeof(Trade) }));
        });
    }

    [Test]
    public void IsClosedFollowsClose()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));

        Assert.That(sub.IsClosed, Is.False);
        sub.Close();
        Assert.That(sub.IsClosed, Is.True);
        sub.Dispose();
    }

    [Test]
    public void EventsBatchLimitRoundTrips()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));

        Assert.That(sub.EventsBatchLimit, Is.EqualTo(DXFeedSubscription.OptimalBatchLimit));

        sub.EventsBatchLimit = 5;
        Assert.That(sub.GetEventsBatchLimit(), Is.EqualTo(5));

        sub.SetEventsBatchLimit(DXFeedSubscription.MaxBatchLimit);
        Assert.That(sub.EventsBatchLimit, Is.EqualTo(DXFeedSubscription.MaxBatchLimit));

        Assert.Throws<JavaException>(() => sub.SetEventsBatchLimit(-1));
        Assert.That(sub.EventsBatchLimit, Is.EqualTo(DXFeedSubscription.MaxBatchLimit));
    }

    [Test]
    public void SymbolsAndAggregationPeriodRoundTrip()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));

        Assert.That(sub.GetSymbols(), Is.Empty);

        sub.AddSymbols("A", "B");
        sub.AggregationPeriod = TimeSpan.FromSeconds(1);

        Assert.Multiple(() =>
        {
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new object[] { "A", "B" }));
            Assert.That(sub.GetAggregationPeriod(), Is.EqualTo(TimeSpan.FromSeconds(1)));
        });
    }

    private static List<Type> ReceiveTypes(DXEndpoint endpoint, DXFeedSubscription sub, int count)
    {
        var types = new ConcurrentQueue<Type>();
        var received = new CountdownEvent(count);
        sub.AddEventListener(events => Record(events, types, received));
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 1 }, new Trade("A") { Price = 2 });
        Assert.That(received.Wait(Timeout), Is.True, "The subscription has not received the events");
        return types.ToList();
    }

    private static void Record(IEnumerable<IEventType> events, ConcurrentQueue<Type> types, CountdownEvent received)
    {
        foreach (var e in events)
        {
            types.Enqueue(e.GetType());
            if (received.CurrentCount > 0)
            {
                received.Signal();
            }
        }
    }
}
