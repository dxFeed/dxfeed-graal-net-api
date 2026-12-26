// <copyright file="TsxOrderSourceTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class TsxOrderSourceTest
{
    [TestCase("TSX")]
    [TestCase("tsx")]
    [TestCase("TSXV")]
    [TestCase("tsxv")]
    public void AnOrderIsPublishedAndReceivedOnTheSource(string name)
    {
        var source = OrderSource.ValueOf(name);
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Order));
        using var orders = new BlockingCollection<Order>();
        subscription.AddEventListener(events =>
        {
            foreach (var order in events.OfType<Order>())
            {
                orders.Add(order);
            }
        });
        subscription.AddSymbols(new IndexedEventSubscriptionSymbol("SHOP", source));
        var published =
            new Order("SHOP") { Index = 1, EventSource = source, OrderSide = Side.Buy, Price = 10.5, Size = 100 };
        endpoint.GetPublisher().PublishEvents(published);

        Assert.That(orders.TryTake(out var received, TimeSpan.FromSeconds(10)), Is.True, "No order");
        Assert.Multiple(() =>
        {
            Assert.That(received!.EventSource, Is.SameAs(source));
            Assert.That(received.EventSymbol, Is.EqualTo("SHOP"));
            Assert.That(received.Index, Is.EqualTo(published.Index)); // The source is a part of the index.
            Assert.That((received.Price, received.Size), Is.EqualTo((10.5, 100.0)));
        });
    }
}
