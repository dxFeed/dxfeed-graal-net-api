// <copyright file="DXFeedSubscriptionExecutorTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Executors;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// The executor of a <see cref="DXFeedSubscription"/> and its decorated symbols.
/// </summary>
[TestFixture]
public class DXFeedSubscriptionExecutorTest
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Test]
    public void TheListenerRunsOnlyInsideProcessAllPendingTasksOnTheCallingThread()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var executor = InPlaceExecutor.Create();
        sub.SetExecutor(executor);
        var received = new List<(string? Symbol, int ThreadId)>();
        sub.AddEventListener(events =>
        {
            lock (received)
            {
                received.AddRange(events.Select(e => (e.EventSymbol, Environment.CurrentManagedThreadId)));
            }
        });
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A"));

        // The executor of the endpoint (a thread pool) would deliver the event by now.
        Thread.Sleep(300);
        lock (received)
        {
            Assert.That(received, Is.Empty, "The listener must not run before the pending tasks are processed");
        }

        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < Wait)
        {
            executor.ProcessAllPendingTasks();
            lock (received)
            {
                if (received.Count > 0)
                {
                    break;
                }
            }

            Thread.Sleep(10);
        }

        lock (received)
        {
            Assert.That(received, Is.EqualTo(new[] { ("A", Environment.CurrentManagedThreadId) }));
        }
    }

    [Test]
    public void GetExecutorReturnsTheExecutorThatWasSet()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));
        var executor = InPlaceExecutor.Create();

        var before = sub.GetExecutor();
        sub.SetExecutor(executor);
        var set = sub.GetExecutor();
        sub.SetExecutor(null);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Null);
            Assert.That(set, Is.SameAs(executor));
            Assert.That(sub.GetExecutor(), Is.Null);
        });
    }

    [Test]
    public void AResetExecutorGivesTheEventsToTheExecutorOfTheEndpointAgain()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.SetExecutor(InPlaceExecutor.Create());
        sub.SetExecutor(null);
        using var received = new ManualResetEventSlim();
        sub.AddEventListener(_ => received.Set());
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A"));

        Assert.That(received.Wait(Wait), Is.True);
    }

    [Test]
    public void SetExecutorFailsForASubscriptionWithAQueue()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        using var queue = new EventQueue(sub);

        var e = Assert.Throws<JavaException>(() => sub.SetExecutor(InPlaceExecutor.Create()));
        Assert.Multiple(() =>
        {
            Assert.That(e!.JavaClassName, Is.EqualTo("java.lang.IllegalStateException"));
            Assert.That(sub.GetExecutor(), Is.Null);
        });
    }

    [Test]
    public void AQueueCannotBeCreatedForASubscriptionWithAnExecutor()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.SetExecutor(InPlaceExecutor.Create());

        var e = Assert.Throws<JavaException>(() => _ = new EventQueue(sub));
        Assert.That(e!.JavaClassName, Is.EqualTo("java.lang.IllegalStateException"));
    }

    [Test]
    public void SetExecutorWithADisposedExecutorThrowsObjectDisposedException()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));
        var executor = InPlaceExecutor.Create();
        executor.Dispose();

        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => sub.SetExecutor(executor));
            Assert.That(sub.GetExecutor(), Is.Null);
        });
    }

    [Test]
    public void SetExecutorWithAnExecutorWithoutANativeExecutorThrowsArgumentException()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));
        // The public constructor is for the marshaling only: it makes no native executor.
        using var executor = new InPlaceExecutor();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => sub.SetExecutor(executor));
            Assert.That(sub.GetExecutor(), Is.Null);
        });
    }

    [Test]
    public void AChangeHandlerCanSetTheExecutorWhileAnotherThreadChangesTheSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var executor = InPlaceExecutor.Create();
        sub.SymbolsAdded += (_, _) =>
        {
            sub.SetExecutor(executor);
            _ = sub.GetExecutor();
        };

        var adders = Enumerable.Range(0, 4)
            .Select(i => Task.Run(() =>
            {
                for (var j = 0; j < 50; ++j)
                {
                    sub.AddSymbols($"S{i}-{j}");
                }
            }))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(Task.WaitAll(adders, Wait), Is.True, "The symbol changes must not deadlock");
            Assert.That(sub.GetExecutor(), Is.SameAs(executor));
        });
    }

    [Test]
    public void TheExecutorMembersOfADisposedSubscriptionThrowObjectDisposedException()
    {
        var sub = new DXFeedSubscription(typeof(Quote));
        sub.Dispose();

        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => sub.GetExecutor());
            Assert.Throws<ObjectDisposedException>(() => sub.SetExecutor(InPlaceExecutor.Create()));
            Assert.Throws<ObjectDisposedException>(() => sub.SetExecutor(null));
            Assert.Throws<ObjectDisposedException>(() => sub.GetDecoratedSymbols());
        });
    }

    [Test]
    public void TheDecoratedSymbolsOfAnOrdinarySubscriptionAreTheSymbols()
    {
        using var sub = new DXFeedSubscription(typeof(Order));
        var indexed = new IndexedEventSubscriptionSymbol("A", OrderSource.NTV);
        sub.AddSymbols(WildcardSymbol.All, indexed, "B");

        var symbols = sub.GetSymbols();
        var decorated = sub.GetDecoratedSymbols();

        Assert.Multiple(() =>
        {
            Assert.That(decorated, Is.EquivalentTo(new object[] { WildcardSymbol.All, indexed, "B" }));
            Assert.That(symbols, Is.EquivalentTo(decorated));
        });
    }

    [Test]
    public void TheDecoratedSymbolsOfATimeSeriesSubscriptionHaveTheFromTime()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(TimeAndSale));
        sub.FromTime = 5000;
        sub.AddSymbols("A");

        var symbols = sub.GetSymbols();
        var decorated = sub.GetDecoratedSymbols();

        Assert.Multiple(() =>
        {
            Assert.That(symbols, Is.EqualTo(new object[] { "A" }));
            Assert.That(decorated, Has.Count.EqualTo(1));
            var symbol = decorated.Single() as TimeSeriesSubscriptionSymbol;
            Assert.That(symbol, Is.Not.Null, "The symbol must be a TimeSeriesSubscriptionSymbol");
            Assert.That(symbol!.EventSymbol, Is.EqualTo("A"));
            Assert.That(symbol.FromTime, Is.EqualTo(5000));
        });
    }
}
