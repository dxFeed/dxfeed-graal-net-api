// <copyright file="EventQueueWakeUpAndDroppedEventsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class EventQueueWakeUpAndDroppedEventsTest
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    [Test]
    public void AFreshQueueHasNoDroppedEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var bound = new EventQueue(sub);
        using var shared = EventQueue.CreateShared();

        Assert.Multiple(() =>
        {
            Assert.That(bound.DroppedEvents, Is.Zero);
            Assert.That(bound.GetDroppedEvents(), Is.Zero);
            Assert.That(shared.DroppedEvents, Is.Zero);
        });
    }

    [Test]
    public void PolledEventsAreNotCountedAsDropped()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2, 3));
        var polled = 0;
        while (polled < 3)
        {
            var events = queue.Poll(Wait, 0);
            Assert.That(events, Is.Not.Null.And.Not.Empty, $"No events after {polled}");
            polled += events!.Count;
        }

        Assert.That(queue.DroppedEvents, Is.Zero);
    }

    [Test]
    public void WakeUpEndsAnInfinitePollWithAnEmptyListAndKeepsTheQueueOpen()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        var result = PollOnThread(queue, Timeout.InfiniteTimeSpan, queue.WakeUp);

        Assert.Multiple(() =>
        {
            Assert.That(result.Events, Is.Not.Null.And.Empty, "A woken poll gives an empty list");
            Assert.That(result.Elapsed, Is.LessThan(Wait), "The wake-up ends the poll at once");
            Assert.That(sub.IsClosed, Is.False);
        });

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));
        Assert.That(queue.Poll(Wait, 0), Has.Count.EqualTo(1), "The queue stays open");
    }

    [Test]
    public void WakeUpEndsAPollOfASharedQueue()
    {
        using var queue = EventQueue.CreateShared();

        var result = PollOnThread(queue, Timeout.InfiniteTimeSpan, queue.WakeUp);

        Assert.Multiple(() =>
        {
            Assert.That(result.Events, Is.Not.Null.And.Empty);
            Assert.That(result.Elapsed, Is.LessThan(Wait));
        });
    }

    [Test]
    public void SeveralWakeUpsBeforeAPollWakeUpOnePoll()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var queue = new EventQueue(sub);
        sub.AddSymbols("A");

        queue.WakeUp();
        queue.WakeUp();
        var first = Stopwatch.StartNew();
        var woken = queue.Poll(Wait + Wait, 0);
        first.Stop();
        var second = Stopwatch.StartNew();
        var timedOut = queue.Poll(TimeSpan.FromMilliseconds(300), 0);
        second.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(woken, Is.Not.Null.And.Empty);
            Assert.That(first.Elapsed, Is.LessThan(Wait), "The stored wake-up ends the next poll at once");
            Assert.That(timedOut, Is.Not.Null.And.Empty);
            Assert.That(
                second.Elapsed,
                Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250)),
                "The second poll waits for its timeout");
        });
    }

    [Test]
    public void TheMembersThrowAfterDispose()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var queue = new EventQueue(sub);
        queue.Dispose();

        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => queue.WakeUp());
            Assert.Throws<ObjectDisposedException>(() => _ = queue.DroppedEvents);
            Assert.Throws<ObjectDisposedException>(() => queue.GetDroppedEvents());
        });
    }

    private static TimeAndSale[] Sales(string symbol, params int[] values) =>
        values.Select(v => new TimeAndSale(symbol) { Price = v, Size = v * 10, Sequence = v }).ToArray();

    /// <summary>
    /// Starts a poll with the timeout on another thread, runs the action once the poll is blocked, and returns what
    /// the poll returned and how long it took.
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
                // A first poll attaches the thread to the isolate, so that the long poll below reaches the native
                // library well within the pause before the action.
                queue.Poll(TimeSpan.Zero, 0);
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

        // Let the poll block in the native library before the action; a wake-up that comes first is kept for the
        // poll, so the result is the same either way.
        Thread.Sleep(200);
        action();
        Assert.Multiple(() =>
        {
            Assert.That(poller.Join(Wait), Is.True, "The poll did not end");
            Assert.That(failure, Is.Null);
        });
        return (events, stopwatch.Elapsed);
    }
}
