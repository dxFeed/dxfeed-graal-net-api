// <copyright file="DXPublisherSubscriptionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// <see cref="DXPublisher.GetSubscription"/> and the events of <see cref="DXPublisherSubscription"/> on a local hub:
/// the feed and the publisher of one endpoint in one process.
/// </summary>
[TestFixture]
public class DXPublisherSubscriptionTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The time to wait for a notification that must not come.
    /// </summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(300);

    [Test]
    public void GetSubscriptionReturnsOneInstancePerEventType()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var publisher = endpoint.GetPublisher();

        var profiles = publisher.GetSubscription(typeof(Profile));

        Assert.Multiple(() =>
        {
            Assert.That(publisher.GetSubscription(typeof(Profile)), Is.SameAs(profiles));
            Assert.That(publisher.GetSubscription(typeof(Quote)), Is.Not.SameAs(profiles));
            Assert.That(profiles.IsClosed, Is.False);
            Assert.That(profiles.GetEventTypes(), Is.EquivalentTo(new[] { typeof(Profile) }));
            Assert.That(profiles.IsContainsEventType(typeof(Profile)), Is.True);
            Assert.That(profiles.IsContainsEventType(typeof(Quote)), Is.False);
            Assert.That(() => profiles.GetEventTypes().Add(typeof(Quote)), Throws.InstanceOf<NotSupportedException>());
        });
    }

    [Test]
    public void GetSubscriptionRejectsInvalidEventTypes()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var publisher = endpoint.GetPublisher();

        Assert.Multiple(() =>
        {
            Assert.That(() => publisher.GetSubscription(null!), Throws.ArgumentNullException);
            Assert.That(() => publisher.GetSubscription(typeof(string)), Throws.ArgumentException);
        });
    }

    [Test]
    public void FeedSubscriptionRaisesSymbolsAdded()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var added = new SymbolCollector();
        endpoint.GetPublisher().GetSubscription(typeof(Profile)).SymbolsAdded += added.OnChanged;

        using var feedSub = Subscribe(endpoint, "A", "B");

        Assert.That(added.WaitFor("A", "B"), Is.True, "Expected A and B to be added");
    }

    [Test]
    public void EveryAddedHandlerReceivesTheSubscribedSymbolsFirst()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var probe = new SymbolCollector();
        subscription.SymbolsAdded += probe.OnChanged;
        using var feedSub = Subscribe(endpoint, "A", "B");
        Assert.That(probe.WaitFor("A", "B"), Is.True);

        var first = new SymbolCollector();
        var second = new SymbolCollector();
        subscription.SymbolsAdded += first.OnChanged;
        subscription.SymbolsAdded += second.OnChanged;

        // The replay runs on this thread before += returns.
        Assert.Multiple(() =>
        {
            Assert.That(first.Snapshot(), Is.EquivalentTo(new object[] { "A", "B" }));
            Assert.That(second.Snapshot(), Is.EquivalentTo(new object[] { "A", "B" }));
        });
    }

    [Test]
    public void FeedUnsubscriptionRaisesSymbolsRemoved()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var added = new SymbolCollector();
        var removed = new SymbolCollector();
        subscription.SymbolsAdded += added.OnChanged;
        subscription.SymbolsRemoved += removed.OnChanged;
        var feedSub = Subscribe(endpoint, "A", "B");
        Assert.That(added.WaitFor("A", "B"), Is.True);

        feedSub.RemoveSymbols("A");
        Assert.Multiple(() =>
        {
            Assert.That(removed.WaitFor("A"), Is.True, "Expected A to be removed");
            Assert.That(removed.Snapshot(), Does.Not.Contain("B"));
        });

        feedSub.Close();
        Assert.That(removed.WaitFor("A", "B"), Is.True, "Expected B to be removed when the feed subscription closes");
        feedSub.Dispose();
    }

    [Test]
    public void RemovedHandlerIsNotInvokedAgainAndRemovalRaisesNoClose()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var removedHandler = new SymbolCollector();
        var probe = new SymbolCollector();
        var closedCount = 0;
        EventHandler onClosed = (_, _) => Interlocked.Increment(ref closedCount);
        subscription.SymbolsAdded += removedHandler.OnChanged;
        subscription.SymbolsAdded += probe.OnChanged;
        subscription.SubscriptionClosed += onClosed;

        subscription.SymbolsAdded -= removedHandler.OnChanged;
        subscription.SubscriptionClosed -= onClosed;
        using var feedSub = Subscribe(endpoint, "C");
        Assert.That(probe.WaitFor("C"), Is.True);
        endpoint.Close();

        Assert.Multiple(() =>
        {
            Assert.That(removedHandler.Snapshot(), Is.Empty);
            Assert.That(Volatile.Read(ref closedCount), Is.Zero);
        });
    }

    [Test]
    public void EndpointCloseRaisesSubscriptionClosedOnceAndEndsTheHandlers()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var closedCount = 0;
        var invokedAfterClose = 0;
        var closeReturned = false;
        subscription.SubscriptionClosed += (sender, _) =>
        {
            Assert.That(sender, Is.SameAs(subscription));
            Interlocked.Increment(ref closedCount);
        };
        subscription.SymbolsAdded += (_, _) =>
        {
            if (Volatile.Read(ref closeReturned))
            {
                Interlocked.Increment(ref invokedAfterClose);
            }
        };
        var feedSub = Subscribe(endpoint, "A");

        endpoint.Close();
        Volatile.Write(ref closeReturned, true);

        Assert.Multiple(() =>
        {
            Assert.That(Volatile.Read(ref closedCount), Is.EqualTo(1), "SubscriptionClosed before Close() returns");
            Assert.That(subscription.IsClosed, Is.True);
        });

        var lateHandler = new SymbolCollector();
        Assert.DoesNotThrow(() => subscription.SymbolsAdded += lateHandler.OnChanged);
        feedSub.AddSymbols("B");
        Thread.Sleep(Quiet);
        Assert.Multiple(() =>
        {
            Assert.That(lateHandler.Snapshot(), Is.Empty);
            Assert.That(Volatile.Read(ref invokedAfterClose), Is.Zero);
            Assert.That(Volatile.Read(ref closedCount), Is.EqualTo(1));
        });
        feedSub.Dispose();
    }

    [Test]
    public void GetSubscriptionAfterEndpointCloseReturnsClosedSubscription()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var publisher = endpoint.GetPublisher();
        endpoint.Close();

        var subscription = publisher.GetSubscription(typeof(Profile));

        Assert.Multiple(() =>
        {
            Assert.That(subscription.IsClosed, Is.True);
            Assert.That(subscription.GetEventTypes(), Is.EquivalentTo(new[] { typeof(Profile) }));
            Assert.That(() => subscription.SymbolsAdded += (_, _) => { }, Throws.Nothing);
        });
    }

    [Test]
    public void PublisherObtainedAfterEndpointCloseReturnsClosedSubscription()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        endpoint.Close();

        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));

        Assert.That(subscription.IsClosed, Is.True);
    }

    [Test]
    public void HandlerPublishesProfilesForAddedSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var publisher = endpoint.GetPublisher();
        publisher.GetSubscription(typeof(Profile)).SymbolsAdded += (_, e) =>
            publisher.PublishEvents(e.Symbols.OfType<string>()
                .Select(s => (IEventType)new Profile(s) { Description = "Test symbol" }));
        var received = new TaskCompletionSource<Profile>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var feedSub = endpoint.GetFeed().CreateSubscription(typeof(Profile));
        feedSub.AddEventListener(events =>
        {
            foreach (var profile in events.OfType<Profile>())
            {
                received.TrySetResult(profile);
            }
        });

        feedSub.AddSymbols("AAPL:TEST");

        Assert.That(received.Task.Wait(Timeout), Is.True, "Expected the published profile");
        Assert.Multiple(() =>
        {
            Assert.That(received.Task.Result.EventSymbol, Is.EqualTo("AAPL:TEST"));
            Assert.That(received.Task.Result.Description, Is.EqualTo("Test symbol"));
        });
    }

    [Test]
    public void ThrowingHandlerDoesNotStopOtherHandlers()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var probe = new SymbolCollector();
        subscription.SymbolsAdded += (_, _) => throw new InvalidOperationException("Expected by the test");
        subscription.SymbolsAdded += probe.OnChanged;

        using var feedSub = Subscribe(endpoint, "A");

        Assert.That(probe.WaitFor("A"), Is.True);
    }

    [Test]
    public void EndpointCloseFromHandlerDoesNotDeadlock()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var closed = new ManualResetEventSlim();
        subscription.SymbolsAdded += (_, _) =>
        {
            endpoint.Close();
            closed.Set();
        };

        var feedSub = Subscribe(endpoint, "A");

        Assert.Multiple(() =>
        {
            Assert.That(closed.Wait(Timeout), Is.True, "Expected Close() from a handler to return");
            Assert.That(subscription.IsClosed, Is.True);
        });
        feedSub.Dispose();
    }

    [Test]
    public void HandlerRemovingItselfDuringReplayIsInvokedOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var probe = new SymbolCollector();
        subscription.SymbolsAdded += probe.OnChanged;
        using var feedSub = Subscribe(endpoint, "A");
        Assert.That(probe.WaitFor("A"), Is.True);

        var calls = 0;
        EventHandler<SymbolsChangedEventArgs>? selfRemoving = null;
        selfRemoving = (_, _) =>
        {
            Interlocked.Increment(ref calls);
            subscription.SymbolsAdded -= selfRemoving;
        };
        subscription.SymbolsAdded += selfRemoving;
        Assert.That(Volatile.Read(ref calls), Is.EqualTo(1), "Expected the replay");

        feedSub.AddSymbols("B");
        Assert.That(probe.WaitFor("B"), Is.True);
        Thread.Sleep(Quiet);
        Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
    }

    [Test]
    public void ConcurrentHandlerAdditionsDuringCloseAreSafe()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var subscription = endpoint.GetPublisher().GetSubscription(typeof(Profile));
        var feedSub = Subscribe(endpoint, "A", "B", "C");
        var closeReturned = false;
        var invokedAfterClose = 0;
        var errors = new List<Exception>();
        using var start = new Barrier(5);
        EventHandler<SymbolsChangedEventArgs> handler = (_, _) =>
        {
            if (Volatile.Read(ref closeReturned))
            {
                Interlocked.Increment(ref invokedAfterClose);
            }
        };
        var adders = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
        {
            start.SignalAndWait();
            try
            {
                for (var i = 0; i < 50; ++i)
                {
                    subscription.SymbolsAdded += handler;
                    subscription.SymbolsRemoved += handler;
                }
            }
            catch (Exception e)
            {
                lock (errors)
                {
                    errors.Add(e);
                }
            }
        })).ToList();
        adders.ForEach(t => t.Start());

        start.SignalAndWait();
        endpoint.Close();
        Volatile.Write(ref closeReturned, true);

        Assert.That(adders.TrueForAll(t => t.Join(Timeout)), Is.True, "Expected the adders to finish");
        feedSub.AddSymbols("D");
        Thread.Sleep(Quiet);
        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty);
            Assert.That(Volatile.Read(ref invokedAfterClose), Is.Zero);
            Assert.That(subscription.IsClosed, Is.True);
        });
        feedSub.Dispose();
    }

    [Test]
    public void TimeSeriesSubscriptionIsReportedWithItsTime()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var added = new SymbolCollector();
        endpoint.GetPublisher().GetSubscription(typeof(TimeAndSale)).SymbolsAdded += added.OnChanged;
        using var feedSub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(TimeAndSale));
        feedSub.AddEventListener(_ => { });
        var fromTime = DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeMilliseconds();
        feedSub.FromTime = fromTime;

        feedSub.AddSymbols("A");

        Assert.That(
            added.WaitUntil(symbols => symbols.OfType<TimeSeriesSubscriptionSymbol<object>>()
                .Any(s => Equals(s.EventSymbol, "A"))),
            Is.True,
            "Expected a time series symbol of A");
        var symbol = added.Snapshot().OfType<TimeSeriesSubscriptionSymbol<object>>().First();
        Assert.That(symbol.FromTime, Is.EqualTo(fromTime));
    }

    /// <summary>
    /// Subscribes the feed of the endpoint to profiles of the symbols, with an event listener.
    /// </summary>
    private static DXFeedSubscription Subscribe(DXEndpoint endpoint, params string[] symbols)
    {
        var feedSub = endpoint.GetFeed().CreateSubscription(typeof(Profile));
        feedSub.AddEventListener(_ => { });
        feedSub.AddSymbols(symbols);
        return feedSub;
    }

    /// <summary>
    /// Collects the symbols of the change events and lets the test wait for them.
    /// </summary>
    private sealed class SymbolCollector
    {
        private readonly HashSet<object> _symbols = new();

        public void OnChanged(object? sender, SymbolsChangedEventArgs e)
        {
            lock (_symbols)
            {
                _symbols.UnionWith(e.Symbols);
                Monitor.PulseAll(_symbols);
            }
        }

        public bool WaitFor(params object[] expected) =>
            WaitUntil(symbols => expected.All(symbols.Contains));

        public bool WaitUntil(Func<HashSet<object>, bool> condition)
        {
            var deadline = DateTime.UtcNow + Timeout;
            lock (_symbols)
            {
                while (!condition(_symbols))
                {
                    var left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(_symbols, left))
                    {
                        return condition(_symbols);
                    }
                }

                return true;
            }
        }

        public List<object> Snapshot()
        {
            lock (_symbols)
            {
                return _symbols.ToList();
            }
        }
    }
}
