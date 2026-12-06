// <copyright file="DXFeedIfSubscribedTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXFeedIfSubscribedTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void GetLastEventIfSubscribedReturnsTheCachedEvent()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Quote));
        var received = new CountdownEvent(1);
        sub.AddEventListener(events => received.Signal(events.Count()));
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 12.5 });
        WaitFor(received);

        var quote = feed.GetLastEventIfSubscribed<Quote>("A");

        Assert.That(quote, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(quote!.EventSymbol, Is.EqualTo("A"));
            Assert.That(quote.BidPrice, Is.EqualTo(12.5));
        });
    }

    [Test]
    public void GetLastEventIfSubscribedIsNullWithoutSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 12.5 });

        Assert.That(feed.GetLastEventIfSubscribed<Quote>("A"), Is.Null);
    }

    [Test]
    public void GetLastEventIfSubscribedIsNullOnAnErrorAndLeavesNoPendingException()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);

        Assert.That(endpoint.GetFeed().GetLastEventIfSubscribed<Quote>(null!), Is.Null);
        Assert.DoesNotThrow(JavaExceptionHandle.ThrowIfJavaThreadExceptionExists);
    }

    [Test]
    public void TheObsoleteMisspelledNameReturnsTheSameEvent()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Quote));
        var received = new CountdownEvent(1);
        sub.AddEventListener(events => received.Signal(events.Count()));
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 12.5 });
        WaitFor(received);

#pragma warning disable CS0618 // The old name is kept for compatibility.
        var quote = feed.GetLasEventIfSubscribed<Quote>("A");
        var unsubscribed = feed.GetLasEventIfSubscribed<Profile>("A");
#pragma warning restore CS0618

        Assert.Multiple(() =>
        {
            Assert.That(quote?.BidPrice, Is.EqualTo(feed.GetLastEventIfSubscribed<Quote>("A")?.BidPrice));
            Assert.That(quote?.BidPrice, Is.EqualTo(12.5));
            Assert.That(unsubscribed, Is.Null);
        });
    }

    [Test]
    public void GetIndexedEventsIfSubscribedReturnsTheCachedEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Order));
        var received = new CountdownEvent(2);
        sub.AddEventListener(events => received.Signal(events.Count()));
        sub.AddSymbols(new IndexedEventSubscriptionSymbol("AAPL", OrderSource.NTV));

        endpoint.GetPublisher().PublishEvents(NewOrder("AAPL", 1, 10), NewOrder("AAPL", 2, 20));
        WaitFor(received);

        var orders = feed.GetIndexedEventsIfSubscribed<Order>("AAPL", OrderSource.NTV);

        Assert.That(orders.Select(o => (o.EventSymbol, o.Index & 0xFFFFFFFF, o.Size)), Is.EqualTo(new[]
        {
            ("AAPL", 1L, 10.0),
            ("AAPL", 2L, 20.0),
        }));
    }

    [Test]
    public void GetIndexedEventsIfSubscribedIsEmptyWithoutSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        endpoint.GetPublisher().PublishEvents(NewOrder("AAPL", 1, 10));

        Assert.That(feed.GetIndexedEventsIfSubscribed<Order>("AAPL", OrderSource.NTV), Is.Empty);
    }

    [Test]
    public void GetIndexedEventsIfSubscribedIsEmptyForAnotherSource()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Order));
        var received = new CountdownEvent(1);
        sub.AddEventListener(events => received.Signal(events.Count()));
        sub.AddSymbols(new IndexedEventSubscriptionSymbol("AAPL", OrderSource.NTV));
        endpoint.GetPublisher().PublishEvents(NewOrder("AAPL", 1, 10));
        WaitFor(received);

        Assert.That(feed.GetIndexedEventsIfSubscribed<Order>("AAPL", OrderSource.ntv), Is.Empty);
    }

    [Test]
    public void GetIndexedEventsIfSubscribedChecksItsArguments()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => feed.GetIndexedEventsIfSubscribed<Order>("AAPL", null!));
            Assert.Throws<JavaException>(() => feed.GetIndexedEventsIfSubscribed<Order>(null!, OrderSource.NTV));
        });
    }

    [Test]
    public void GetTimeSeriesIfSubscribedReturnsTheCachedEventsInTheRange()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Candle));
        var received = new CountdownEvent(3);
        sub.AddEventListener(events => received.Signal(events.Count()));
        sub.AddSymbols(new TimeSeriesSubscriptionSymbol("A", 0));

        endpoint.GetPublisher().PublishEvents(NewCandle("A", 1000), NewCandle("A", 2000), NewCandle("A", 3000));
        WaitFor(received);

        var candles = feed.GetTimeSeriesIfSubscribed<Candle>("A", 2000, long.MaxValue);

        Assert.That(candles.Select(c => (c.EventSymbol, c.Time)), Is.EqualTo(new[] { ("A", 2000L), ("A", 3000L) }));
    }

    [Test]
    public void GetTimeSeriesIfSubscribedIsEmptyWithoutSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        endpoint.GetPublisher().PublishEvents(NewCandle("A", 1000));

        Assert.That(feed.GetTimeSeriesIfSubscribed<Candle>("A", 0, long.MaxValue), Is.Empty);
    }

    [Test]
    public void GetTimeSeriesIfSubscribedFailsForANullSymbol()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);

        Assert.Throws<JavaException>(() =>
            endpoint.GetFeed().GetTimeSeriesIfSubscribed<Candle>(null!, 0, long.MaxValue));
    }

    private static void WaitFor(CountdownEvent received) =>
        Assert.That(received.Wait(Timeout), Is.True, "The subscription has not received the events");

    private static Order NewOrder(string symbol, long index, double size) =>
        new(symbol) { Index = index, EventSource = OrderSource.NTV, Size = size, OrderSide = Side.Buy };

    private static Candle NewCandle(string symbol, long time) =>
        new(CandleSymbol.ValueOf(symbol)) { Time = time, Close = time / 1000.0 };
}
