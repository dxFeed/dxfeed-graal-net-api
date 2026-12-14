// <copyright file="EventQueueTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class EventQueueTest
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    [Test]
    public void PublishedEventsArriveInOrderWithTheirValues()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2, 3));
        var events = PollEvents(queue, 3);

        Assert.Multiple(() =>
        {
            Assert.That(events.Select(e => e.EventSymbol), Is.EqualTo(new[] { "A", "A", "A" }));
            Assert.That(events.Select(e => ((TimeAndSale)e).Price), Is.EqualTo(new[] { 1.0, 2.0, 3.0 }));
            Assert.That(events.Select(e => ((TimeAndSale)e).Size), Is.EqualTo(new[] { 10.0, 20.0, 30.0 }));
            Assert.That(queue.Poll(TimeSpan.Zero, 0), Is.Empty);
        });
    }

    [Test]
    public void APollWithoutEventsReturnsEmptyAfterTheTimeout()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        var stopwatch = Stopwatch.StartNew();
        var events = queue.Poll(TimeSpan.FromMilliseconds(300), 0);
        stopwatch.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(events, Is.Not.Null.And.Empty);
            Assert.That(stopwatch.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250)));
            Assert.That(stopwatch.Elapsed, Is.LessThan(Wait));
        });
    }

    [Test]
    public void ALimitDoesNotSplitABatch()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        // One publication is one batch of the subscription with the default batch limit.
        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2, 3, 4, 5));

        Assert.That(Prices(queue.Poll(Wait, 2)), Is.EqualTo(new[] { 1.0, 2.0, 3.0, 4.0, 5.0 }));
    }

    [Test]
    public void TheLimitSplitsTheEventsBetweenPolls()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));

        // The limit is checked between the batches of the subscription, here of one event each.
        sub.SetEventsBatchLimit(1);
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2, 3, 4, 5));

        var first = queue.Poll(Wait, 2);
        var second = queue.Poll(Wait, 2);
        var third = queue.Poll(Wait, 2);
        Assert.Multiple(() =>
        {
            Assert.That(Prices(first), Is.EqualTo(new[] { 1.0, 2.0 }));
            Assert.That(Prices(second), Is.EqualTo(new[] { 3.0, 4.0 }));
            Assert.That(Prices(third), Is.EqualTo(new[] { 5.0 }));
            Assert.That(queue.Poll(TimeSpan.Zero, 2), Is.Empty);
        });
    }

    [Test]
    public void ClosingTheSubscriptionEndsABlockedPollWithClosed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        var result = PollOnThread(queue, TimeSpan.FromSeconds(10), () => sub.Close());

        Assert.Multiple(() =>
        {
            Assert.That(result.Events, Is.Null, "A closed queue gives null");
            Assert.That(result.Elapsed, Is.LessThan(Wait), "The close ends the poll at once");
            Assert.That(queue.Poll(Wait, 0), Is.Null, "Every later poll gives null at once");
        });
    }

    [Test]
    public void DisposingTheQueueEndsABlockedPollWithClosed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        var result = PollOnThread(queue, TimeSpan.FromSeconds(10), () => queue.Dispose());

        Assert.Multiple(() =>
        {
            Assert.That(result.Events, Is.Null);
            Assert.That(result.Elapsed, Is.LessThan(Wait));
            Assert.That(sub.IsClosed, Is.False, "The subscription stays open");
        });
    }

    [Test]
    public void AQueueOfAClosedSubscriptionIsClosed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        sub.Close();
        using var queue = new EventQueue(sub);

        Assert.That(queue.Poll(Wait, 0), Is.Null);
    }

    [Test]
    public void AnAttachedSubscriptionWithSymbolsIsRefused()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        sub.AddSymbols("A");

        var e = Assert.Throws<JavaException>(() => new EventQueue(sub));
        Assert.That(e!.JavaClassName, Is.EqualTo("java.lang.IllegalStateException"));
    }

    [Test]
    public void ADetachedSubscriptionWithSymbolsGetsTheEventsAfterTheAttach()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = new DXFeedSubscription(typeof(TimeAndSale));
        sub.AddSymbols("A");
        using var queue = new EventQueue(sub);
        sub.Attach(endpoint.GetFeed());

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));

        Assert.That(Prices(PollEvents(queue, 1)), Is.EqualTo(new[] { 1.0 }));
    }

    [Test]
    public void ASubscriptionWithAQueueIsRefused()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);

        var e = Assert.Throws<JavaException>(() => new EventQueue(sub));
        Assert.That(e!.JavaClassName, Is.EqualTo("java.lang.IllegalStateException"));
    }

    [Test]
    public void TheListenersOfTheSubscriptionAreCalledByThePollOnThePollingThread()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var listened = new List<(int Count, int ThreadId)>();
        sub.AddEventListener(events => listened.Add((events.Count(), Environment.CurrentManagedThreadId)));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));
        var events = PollEvents(queue, 1);

        Assert.Multiple(() =>
        {
            Assert.That(Prices(events), Is.EqualTo(new[] { 1.0 }));
            Assert.That(listened, Is.EqualTo(new[] { (1, Environment.CurrentManagedThreadId) }));
        });
    }

    [Test]
    public void DisposingTwiceDoesNothingAndAPollAfterItThrows()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var queue = new EventQueue(sub);

        queue.Dispose();
        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => queue.Dispose());
            Assert.Throws<ObjectDisposedException>(() => queue.Poll(TimeSpan.Zero, 0));
        });
    }

    [Test]
    public void ADisposedSubscriptionIsRefused()
    {
        var sub = new DXFeedSubscription(typeof(TimeAndSale));
        sub.Dispose();

        Assert.Throws<ObjectDisposedException>(() => new EventQueue(sub));
    }

    [Test]
    public void InvalidArgumentsAreRefused()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => new EventQueue(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.Poll(TimeSpan.FromMilliseconds(-2), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.Poll(TimeSpan.Zero, -1));
            Assert.That(queue.Poll(TimeSpan.FromTicks(1), 0), Is.Empty, "A fraction of a millisecond is valid");
        });
    }

    [Test]
    public void AnOldLibraryGivesNotSupportedBeforeTheNativeCall()
    {
        using var sub = new DXFeedSubscription(typeof(TimeAndSale));

        var e = Assert.Throws<NotSupportedException>(() => new EventQueue(sub, new FeatureNative(_ => false)));
        Assert.That(e!.Message, Does.Contain(FeatureNative.EventQueue).And.Contain("3.13.0"));
    }

    [Test]
    public void APollingThreadReceivesTheEventsAndEndsWithTheSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");
        var received = new List<IEventType>();
        Exception? failure = null;
        var poller = new Thread(() =>
        {
            try
            {
                while (queue.Poll(TimeSpan.FromMilliseconds(100), 4096) is { } events)
                {
                    lock (received)
                    {
                        received.AddRange(events);
                    }
                }
            }
            catch (Exception e)
            {
                failure = e;
            }
        })
        {
            IsBackground = true,
        };
        poller.Start();

        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2, 3));
        var stopwatch = Stopwatch.StartNew();
        while (Count(received) < 3 && stopwatch.Elapsed < Wait)
        {
            Thread.Sleep(10);
        }

        sub.Close();
        Assert.Multiple(() =>
        {
            Assert.That(poller.Join(Wait), Is.True, "The thread ends when the subscription closes");
            Assert.That(failure, Is.Null);
            Assert.That(Prices(received), Is.EqualTo(new[] { 1.0, 2.0, 3.0 }));
        });
    }

    [Test]
    public void ASharedQueueGivesTheEventsOfEachSubscriptionWithItsTag()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var first = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var second = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = EventQueue.CreateShared();
        queue.Attach(first, 1);
        queue.Attach(second, -2);
        first.AddSymbols("A");
        second.AddSymbols("B");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2));
        endpoint.GetPublisher().PublishEvents(Sales("B", 3));
        var events = PollTaggedEvents(queue, 3);

        Assert.Multiple(() =>
        {
            Assert.That(
                events.Select(e => (e.Event.EventSymbol, e.Tag, ((TimeAndSale)e.Event).Price)),
                Is.EquivalentTo(new[] { ("A", 1L, 1.0), ("A", 1L, 2.0), ("B", -2L, 3.0) }));
            Assert.That(
                events.Where(e => e.Tag == 1).Select(e => ((TimeAndSale)e.Event).Price),
                Is.EqualTo(new[] { 1.0, 2.0 }),
                "The events of one subscription keep their order");
            Assert.That(queue.PollTagged(TimeSpan.Zero, 0), Is.Empty);
        });
    }

    [Test]
    public void APollOfASharedQueueGivesTheEventsOfAllSubscriptions()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var first = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var second = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = EventQueue.CreateShared();
        queue.Attach(first, 1);
        queue.Attach(second, 1);
        first.AddSymbols("A");
        second.AddSymbols("B");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));
        endpoint.GetPublisher().PublishEvents(Sales("B", 2));

        Assert.That(PollEvents(queue, 2).Select(e => e.EventSymbol), Is.EquivalentTo(new[] { "A", "B" }));
    }

    [Test]
    public void APollOfASharedQueueWithoutSubscriptionsWaitsForTheTimeout()
    {
        using var queue = EventQueue.CreateShared();

        var stopwatch = Stopwatch.StartNew();
        var events = queue.PollTagged(TimeSpan.FromMilliseconds(300), 0);
        stopwatch.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(events, Is.Not.Null.And.Empty);
            Assert.That(stopwatch.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250)));
        });
    }

    [Test]
    public void ClosingAnAttachedSubscriptionKeepsTheSharedQueueOpen()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var first = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var second = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = EventQueue.CreateShared();
        queue.Attach(first, 1);
        queue.Attach(second, 2);
        first.AddSymbols("A");
        second.AddSymbols("B");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));
        var earlier = PollTaggedEvents(queue, 1);
        first.Close();
        endpoint.GetPublisher().PublishEvents(Sales("B", 2));
        var later = PollTaggedEvents(queue, 1);

        Assert.Multiple(() =>
        {
            Assert.That(earlier.Select(e => e.Tag), Is.EqualTo(new[] { 1L }));
            Assert.That(later.Select(e => e.Tag), Is.EqualTo(new[] { 2L }), "The queue stays open");
            Assert.That(queue.PollTagged(TimeSpan.FromMilliseconds(100), 0), Is.Empty);
        });
    }

    [Test]
    public void DisposingASharedQueueEndsABlockedPollAndKeepsTheSubscriptionsOpen()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var queue = EventQueue.CreateShared();
        queue.Attach(sub, 1);
        sub.AddSymbols("A");

        var result = PollOnThread(queue, TimeSpan.FromSeconds(10), () => queue.Dispose());

        Assert.Multiple(() =>
        {
            Assert.That(result.Events, Is.Null);
            Assert.That(result.Elapsed, Is.LessThan(Wait));
            Assert.That(sub.IsClosed, Is.False);
            Assert.Throws<ObjectDisposedException>(() => queue.PollTagged(TimeSpan.Zero, 0));
            Assert.Throws<ObjectDisposedException>(() => queue.Attach(sub, 1));
        });
    }

    [Test]
    public void APollTaggedOfABoundQueueGivesTheTagZero()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));

        Assert.That(PollTaggedEvents(queue, 1).Select(e => e.Tag), Is.EqualTo(new[] { 0L }));
    }

    [Test]
    public void ABoundQueueRefusesAnAttach()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var other = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);

        Assert.Throws<InvalidOperationException>(() => queue.Attach(other, 1));
    }

    [Test]
    public void ASharedQueueRefusesASubscriptionWithSymbolsOrWithAQueue()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var withSymbols = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        withSymbols.AddSymbols("A");
        using var withQueue = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var bound = new EventQueue(withQueue);
        using var attached = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = EventQueue.CreateShared();
        queue.Attach(attached, 1);

        Assert.Multiple(() =>
        {
            Assert.That(
                Assert.Throws<JavaException>(() => queue.Attach(withSymbols, 1))!.JavaClassName,
                Is.EqualTo("java.lang.IllegalStateException"));
            Assert.That(
                Assert.Throws<JavaException>(() => queue.Attach(withQueue, 1))!.JavaClassName,
                Is.EqualTo("java.lang.IllegalStateException"));
            Assert.That(
                Assert.Throws<JavaException>(() => queue.Attach(attached, 2))!.JavaClassName,
                Is.EqualTo("java.lang.IllegalStateException"));
            Assert.That(
                Assert.Throws<JavaException>(() => new EventQueue(attached))!.JavaClassName,
                Is.EqualTo("java.lang.IllegalStateException"));
        });
    }

    [Test]
    public void ADetachedSubscriptionWithSymbolsAttachedToASharedQueueGetsTheEventsAfterTheAttachToAFeed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = new DXFeedSubscription(typeof(TimeAndSale));
        sub.AddSymbols("A");
        using var queue = EventQueue.CreateShared();
        queue.Attach(sub, 7);
        sub.Attach(endpoint.GetFeed());

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));

        Assert.That(PollTaggedEvents(queue, 1).Select(e => e.Tag), Is.EqualTo(new[] { 7L }));
    }

    [Test]
    public void InvalidArgumentsOfASharedQueueAreRefused()
    {
        using var queue = EventQueue.CreateShared();
        var disposed = new DXFeedSubscription(typeof(TimeAndSale));
        disposed.Dispose();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => queue.Attach(null!, 1));
            Assert.Throws<ObjectDisposedException>(() => queue.Attach(disposed, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.PollTagged(TimeSpan.FromMilliseconds(-2), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.PollTagged(TimeSpan.Zero, -1));
        });
    }

    [Test]
    public void AnOldLibraryGivesNotSupportedForTheSharedQueueBeforeTheNativeCall()
    {
        using var sub = new DXFeedSubscription(typeof(TimeAndSale));
        var boundOnly = new FeatureNative(name => name == FeatureNative.EventQueue);
        using var queue = new EventQueue(sub, boundOnly);

        Assert.Multiple(() =>
        {
            var create = Assert.Throws<NotSupportedException>(() => EventQueue.CreateShared(new FeatureNative(_ => false)));
            Assert.That(create!.Message, Does.Contain(FeatureNative.SharedEventQueue).And.Contain("3.13.0"));
            var poll = Assert.Throws<NotSupportedException>(() => queue.PollTagged(TimeSpan.Zero, 0));
            Assert.That(poll!.Message, Does.Contain(FeatureNative.SharedEventQueue));
        });
    }

    [Test]
    public void TaggedEventsAreEqualForTheSameEventObjectAndTag()
    {
        var sale = new TimeAndSale("A");
        var tagged = new TaggedEvent(sale, 3);
        var (e, tag) = tagged;
        var equal = tagged == new TaggedEvent(sale, 3);
        var differ = tagged != new TaggedEvent(sale, 4);

        Assert.Multiple(() =>
        {
            Assert.That(e, Is.SameAs(sale));
            Assert.That(tag, Is.EqualTo(3));
            Assert.That(equal, Is.True);
            Assert.That(tagged.GetHashCode(), Is.EqualTo(new TaggedEvent(sale, 3).GetHashCode()));
            Assert.That(differ, Is.True);
            Assert.That(tagged, Is.Not.EqualTo(new TaggedEvent(new TimeAndSale("A"), 3)), "Equal by the event object");
        });
    }

    private static int Count(List<IEventType> received)
    {
        lock (received)
        {
            return received.Count;
        }
    }

    private static TimeAndSale[] Sales(string symbol, params int[] values) =>
        values.Select(v => new TimeAndSale(symbol) { Price = v, Size = v * 10, Sequence = v }).ToArray();

    private static double[] Prices(IEnumerable<IEventType>? events) =>
        events == null ? Array.Empty<double>() : events.Select(e => ((TimeAndSale)e).Price).ToArray();

    /// <summary>
    /// Polls the queue until it returns <paramref name="count"/> events, failing if a poll waits for
    /// <see cref="Wait"/> without events or the queue closes.
    /// </summary>
    private static List<IEventType> PollEvents(EventQueue queue, int count)
    {
        var events = new List<IEventType>();
        while (events.Count < count)
        {
            var more = queue.Poll(Wait, 0);
            Assert.That(more, Is.Not.Null.And.Not.Empty, $"No events after {events.Count}");
            events.AddRange(more!);
        }

        return events;
    }

    /// <summary>
    /// Polls the queue with tags until it returns <paramref name="count"/> events, failing if a poll waits for
    /// <see cref="Wait"/> without events or the queue closes.
    /// </summary>
    private static List<TaggedEvent> PollTaggedEvents(EventQueue queue, int count)
    {
        var events = new List<TaggedEvent>();
        while (events.Count < count)
        {
            var more = queue.PollTagged(Wait, 0);
            Assert.That(more, Is.Not.Null.And.Not.Empty, $"No events after {events.Count}");
            events.AddRange(more!);
        }

        return events;
    }

    /// <summary>
    /// Starts a poll with the timeout on another thread, runs the action when the poll has started, and waits for
    /// the poll for <see cref="Wait"/> at most.
    /// </summary>
    private static (IReadOnlyList<IEventType>? Events, TimeSpan Elapsed) PollOnThread(
        EventQueue queue,
        TimeSpan timeout,
        Action action)
    {
        IReadOnlyList<IEventType>? events = Array.Empty<IEventType>();
        Exception? failure = null;
        var started = new ManualResetEventSlim();
        var stopwatch = new Stopwatch();
        var poller = new Thread(() =>
        {
            try
            {
                // A first poll attaches the thread to the isolate and compiles the path, so that the long poll
                // below reaches the native library well within the pause before the action.
                if (queue.Poll(TimeSpan.Zero, 0) is not { Count: 0 })
                {
                    throw new InvalidOperationException("The first poll gave events or null");
                }

                started.Set();
                stopwatch.Start();
                events = queue.Poll(timeout, 0);
                stopwatch.Stop();
            }
            catch (Exception e)
            {
                failure = e;
            }
        })
        {
            IsBackground = true,
        };
        poller.Start();
        Assert.That(started.Wait(Wait), Is.True, () => $"The poll did not start: {failure}");

        // Let the poll block in the native library before the action.
        Thread.Sleep(200);
        action();
        Assert.Multiple(() =>
        {
            Assert.That(poller.Join(timeout + Wait), Is.True, "The poll did not end");
            Assert.That(failure, Is.Null);
        });
        return (events, stopwatch.Elapsed);
    }
}
