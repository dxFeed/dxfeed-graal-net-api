// <copyright file="DXPublisherTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXPublisherTest
{
    private const int BatchSize = 5;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void PublishEventsDeliversBatchOfTradesToLocalSubscription() =>
        AssertBatchReceived((publisher, batch) => publisher.PublishEvents(batch));

    [Test]
    public void PublishEventsCollectionOverloadDeliversBatchOfTrades() =>
        AssertBatchReceived((publisher, batch) => publisher.PublishEvents((IEnumerable<IEventType>)batch));

    [Test]
    public void LegacyPublishEventsDeliversTheSameBatch() =>
        AssertBatchReceived((publisher, batch) => publisher.PublishEventsLegacy(batch));

    [Test]
    public void PublishEventsOnClosedEndpointIsSilentNoOp()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var publisher = endpoint.GetPublisher();
        endpoint.Close();

        // The Java publisher ignores events after the close, with no exception: the behaviour is the same on both entry points.
        Assert.DoesNotThrow(() => publisher.PublishEvents(NewTrade(0)));
    }

    [Test]
    public void LegacyPublishEventsOnClosedEndpointIsSilentNoOp()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var publisher = endpoint.GetPublisher();
        endpoint.Close();

        Assert.DoesNotThrow(() => publisher.PublishEventsLegacy(NewTrade(0)));
    }

    private static void AssertBatchReceived(Action<DXPublisher, IEventType[]> publish)
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Trade));
        var received = new List<Trade>();
        var done = new CountdownEvent(BatchSize);
        sub.AddEventListener(events =>
        {
            foreach (var trade in events.OfType<Trade>())
            {
                lock (received)
                {
                    received.Add(trade);
                }

                done.Signal();
            }
        });
        var symbols = Enumerable.Range(0, BatchSize).Select(i => "T" + i).ToArray();
        sub.AddSymbols(symbols);

        publish(endpoint.GetPublisher(), Enumerable.Range(0, BatchSize).Select(i => (IEventType)NewTrade(i)).ToArray());

        Assert.That(done.Wait(Timeout), Is.True, "Expected the whole batch to be received");
        lock (received)
        {
            foreach (var trade in received)
            {
                var i = int.Parse(trade.EventSymbol!.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
                Assert.Multiple(() =>
                {
                    Assert.That(trade.Price, Is.EqualTo(100.5 + i));
                    Assert.That(trade.Size, Is.EqualTo(10 + i));
                    Assert.That(trade.DayVolume, Is.EqualTo(1000 + i));
                });
            }

            Assert.That(received.Select(t => t.EventSymbol), Is.EquivalentTo(symbols));
        }
    }

    private static Trade NewTrade(int i) =>
        new("T" + i) { Price = 100.5 + i, Size = 10 + i, DayVolume = 1000 + i };
}
