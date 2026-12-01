// <copyright file="DXFeedSubscriptionChangeEventsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXFeedSubscriptionChangeEventsTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void SymbolsAddedFirstReceivesExistingSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A", "B");
        var received = new SymbolLog();

        sub.SymbolsAdded += received.Handler;

        Assert.That(received.All(), Is.EquivalentTo(new[] { "A", "B" }));
    }

    [Test]
    public void SymbolsAddedAndRemovedReportEveryLaterChange()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A", "B");
        var added = new SymbolLog();
        var removed = new SymbolLog();
        sub.SymbolsAdded += added.Handler;
        sub.SymbolsRemoved += removed.Handler;
        added.Clear();

        sub.AddSymbols("C");
        Assert.That(added.Batches(), Is.EqualTo(new[] { new[] { "C" } }));

        sub.RemoveSymbols("A");
        Assert.That(removed.Batches(), Is.EqualTo(new[] { new[] { "A" } }));

        removed.Clear();
        sub.SetSymbols("B", "D");
        Assert.Multiple(() =>
        {
            Assert.That(removed.All(), Is.EquivalentTo(new[] { "C" }));
            Assert.That(added.All(), Is.EquivalentTo(new[] { "C", "D" }));
        });

        removed.Clear();
        sub.Clear();
        Assert.That(removed.All(), Is.EquivalentTo(new[] { "B", "D" }));
    }

    [Test]
    public void OnlyTheNewHandlerReceivesExistingSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var first = new SymbolLog();
        var second = new SymbolLog();
        sub.SymbolsAdded += first.Handler;
        sub.AddSymbols("A");

        sub.SymbolsAdded += second.Handler;

        Assert.Multiple(() =>
        {
            Assert.That(first.All(), Is.EqualTo(new[] { "A" }));
            Assert.That(second.All(), Is.EqualTo(new[] { "A" }));
        });

        sub.AddSymbols("B");
        Assert.Multiple(() =>
        {
            Assert.That(first.All(), Is.EquivalentTo(new[] { "A", "B" }));
            Assert.That(second.All(), Is.EquivalentTo(new[] { "A", "B" }));
        });
    }

    [Test]
    public void SenderIsTheSubscriptionAndSymbolsAreReadOnly()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        object? sender = null;
        SymbolsChangedEventArgs? args = null;
        sub.SymbolsAdded += (s, e) =>
        {
            sender = s;
            args = e;
        };

        sub.AddSymbols("A");

        Assert.Multiple(() =>
        {
            Assert.That(sender, Is.SameAs(sub));
            Assert.That(args!.Symbols, Is.EquivalentTo(new[] { "A" }));
            Assert.Throws<NotSupportedException>(() => args.Symbols.Add("B"));
        });
    }

    [Test]
    public void SubscriptionClosedIsRaisedOnceByClose()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var closed = 0;
        object? sender = null;
        sub.SubscriptionClosed += (s, _) =>
        {
            sender = s;
            Interlocked.Increment(ref closed);
        };

        sub.Close();
        sub.Close();

        Assert.Multiple(() =>
        {
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(sender, Is.SameAs(sub));
        });
    }

    [Test]
    public void RemovingSubscriptionClosedHandlerDoesNotInvokeIt()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var closed = 0;
        EventHandler handler = (_, _) => Interlocked.Increment(ref closed);
        sub.SubscriptionClosed += handler;

        sub.SubscriptionClosed -= handler;
        Assert.That(closed, Is.EqualTo(0));

        sub.Close();
        Assert.That(closed, Is.EqualTo(0));
    }

    [Test]
    public void ConfigurationChangedIsRaisedOnlyByANewValue()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var changed = 0;
        sub.ConfigurationChanged += (_, _) => Interlocked.Increment(ref changed);

        sub.AggregationPeriod = TimeSpan.FromSeconds(1);
        Assert.That(changed, Is.EqualTo(1));

        sub.AggregationPeriod = TimeSpan.FromSeconds(1);
        Assert.That(changed, Is.EqualTo(1));

        sub.SetAggregationPeriod(TimeSpan.Zero);
        Assert.That(changed, Is.EqualTo(2));
    }

    [Test]
    public void ThrowingHandlerDoesNotStopOtherHandlersOrTheSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var received = new SymbolLog();
        var quotes = new ConcurrentQueue<string>();
        sub.AddEventListener(events =>
        {
            foreach (var e in events)
            {
                quotes.Enqueue(e.EventSymbol!);
            }
        });
        sub.SymbolsAdded += (_, _) => throw new InvalidOperationException("Expected by the test");
        sub.SymbolsAdded += received.Handler;
        sub.SubscriptionClosed += (_, _) => throw new InvalidOperationException("Expected by the test");

        sub.AddSymbols("A");
        sub.AddSymbols("B");
        endpoint.GetPublisher().PublishEvents(new Quote("B"));

        Assert.That(received.All(), Is.EquivalentTo(new[] { "A", "B" }));
        Assert.That(() => quotes.Contains("B"), Is.True.After(10000, 10));
        Assert.DoesNotThrow(sub.Close);
    }

    [Test]
    public void HandlerMayChangeTheSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var received = new SymbolLog();
        sub.SymbolsAdded += received.Handler;
        sub.SymbolsAdded += (_, e) =>
        {
            if (e.Symbols.Contains("A"))
            {
                sub.AddSymbols("B");
            }
        };

        var task = Task.Run(() => sub.AddSymbols("A"));

        Assert.That(task.Wait(Timeout), Is.True, "AddSymbols in a handler deadlocked");
        Assert.Multiple(() =>
        {
            Assert.That(received.All(), Is.EquivalentTo(new[] { "A", "B" }));
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new[] { "A", "B" }));
        });
    }

    [Test]
    public void HandlerMayRemoveItself()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var calls = 0;
        EventHandler<SymbolsChangedEventArgs>? handler = null;
        handler = (_, _) =>
        {
            Interlocked.Increment(ref calls);
            sub.SymbolsAdded -= handler;
        };
        sub.SymbolsAdded += handler;

        var task = Task.Run(() => sub.AddSymbols("A"));

        Assert.That(task.Wait(Timeout), Is.True, "Removing a handler in itself deadlocked");
        sub.AddSymbols("B");
        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void HandlerMayRemoveItselfDuringTheReplayOfExistingSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A");
        var calls = 0;
        EventHandler<SymbolsChangedEventArgs>? handler = null;
        handler = (_, _) =>
        {
            Interlocked.Increment(ref calls);
            sub.SymbolsAdded -= handler;
        };

        sub.SymbolsAdded += handler;
        sub.AddSymbols("B");

        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void SameHandlerAddedTwiceIsInvokedTwiceAndRemovedOneAtATime()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var received = new SymbolLog();
        sub.SymbolsAdded += received.Handler;
        sub.SymbolsAdded += received.Handler;

        sub.AddSymbols("A");
        Assert.That(received.All(), Is.EqualTo(new[] { "A", "A" }));

        received.Clear();
        sub.SymbolsAdded -= received.Handler;
        sub.AddSymbols("B");
        Assert.That(received.All(), Is.EqualTo(new[] { "B" }));

        received.Clear();
        sub.SymbolsAdded -= received.Handler;
        sub.SymbolsAdded -= received.Handler;
        sub.SymbolsAdded -= null;
        sub.SymbolsAdded += null;
        sub.AddSymbols("C");
        Assert.That(received.All(), Is.Empty);
    }

    [Test]
    public void HandlerAddedAfterCloseIsIgnored()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A");
        sub.Close();
        var calls = 0;

        Assert.DoesNotThrow(() =>
        {
            sub.SymbolsAdded += (_, _) => Interlocked.Increment(ref calls);
            sub.SubscriptionClosed += (_, _) => Interlocked.Increment(ref calls);
        });
        sub.AddSymbols("B");
        sub.Close();

        Assert.That(calls, Is.EqualTo(0));
    }

    [Test]
    public void TimeSeriesSymbolIsReportedWithItsDecoration()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var received = new ConcurrentQueue<object>();
        sub.SymbolsAdded += (_, e) =>
        {
            foreach (var symbol in e.Symbols)
            {
                received.Enqueue(symbol);
            }
        };

        sub.AddSymbols(new TimeSeriesSubscriptionSymbol("A", 1000));

        Assert.That(received, Has.Count.EqualTo(1));
        var symbol = received.Single() as TimeSeriesSubscriptionSymbol;
        Assert.That(symbol, Is.Not.Null);
        Assert.That(symbol, Is.EqualTo(new TimeSeriesSubscriptionSymbol("A", 1000)));
        Assert.That(symbol!.FromTime, Is.EqualTo(1000));
    }

    [Test]
    public void DisposeClosesAndRaisesSubscriptionClosedOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var closed = 0;
        var added = new SymbolLog();
        sub.SubscriptionClosed += (_, _) => Interlocked.Increment(ref closed);
        sub.SymbolsAdded += added.Handler;

        sub.Dispose();
        sub.Dispose();
        sub.Close();

        Assert.Multiple(() =>
        {
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(sub.IsClosed, Is.True);
            Assert.DoesNotThrow(() =>
            {
                sub.SymbolsAdded += added.Handler;
                sub.SymbolsAdded -= added.Handler;
                sub.AddEventListener(_ => { });
            });
            Assert.That(added.All(), Is.Empty);
        });
    }

    [Test]
    public void CloseThenDisposeRaisesSubscriptionClosedOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var closed = 0;
        sub.SubscriptionClosed += (_, _) => Interlocked.Increment(ref closed);

        sub.Close();
        sub.Dispose();

        Assert.That(closed, Is.EqualTo(1));
    }

    [Test]
    public void ConcurrentCloseRaisesSubscriptionClosedOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();

        for (var i = 0; i < 100; ++i)
        {
            var sub = feed.CreateSubscription(typeof(Quote));
            var closed = 0;
            sub.SubscriptionClosed += (_, _) => Interlocked.Increment(ref closed);
            using var start = new Barrier(3);
            var tasks = new[]
            {
                Task.Run(() =>
                {
                    start.SignalAndWait();
                    sub.Close();
                }),
                Task.Run(() =>
                {
                    start.SignalAndWait();
                    sub.Dispose();
                }),
            };

            start.SignalAndWait();
            sub.Close();

            Assert.Multiple(() =>
            {
                Assert.That(Task.WaitAll(tasks, Timeout), Is.True, "Concurrent Close deadlocked");
                Assert.That(closed, Is.EqualTo(1));
            });
        }
    }

    [Test]
    public void HandlerIsNotRetainedAfterDispose()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A");

        var weak = AddHandlerAndDispose(sub);

        Assert.That(IsCollected(weak), Is.True, "The handler is still referenced after Dispose");
    }

    [Test]
    public void CloseFromAHandlerDoesNotDeadlockAndEndsTheSubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var closed = 0;
        var added = new SymbolLog();
        sub.SymbolsAdded += (_, e) =>
        {
            if (e.Symbols.Contains("A"))
            {
                sub.Close();
            }
        };
        sub.SymbolsAdded += added.Handler;
        sub.SubscriptionClosed += (_, _) =>
        {
            Interlocked.Increment(ref closed);
            sub.Close();
            sub.Dispose();
        };

        var task = Task.Run(() => sub.AddSymbols("A"));

        Assert.That(task.Wait(Timeout), Is.True, "Close in a handler deadlocked");
        Assert.Multiple(() =>
        {
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(sub.IsClosed, Is.True);

            // The first handler closed the subscription before the second one was invoked.
            Assert.That(added.All(), Is.Empty);
        });
    }

    [Test]
    public void HandlerThatClosesTheSubscriptionIsReleased()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));

        var weak = AddHandlerThatCloses(sub);
        sub.AddSymbols("A");

        // The listener of the handler is released on the thread pool, after its callback returns.
        Assert.That(() => IsCollected(weak), Is.True.After(10000, 50), "The handler is still referenced");
        sub.Dispose();
    }

    [Test]
    public void NoEventListenerCallAfterClose()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var publisher = endpoint.GetPublisher();

        for (var i = 0; i < 20; ++i)
        {
            var sub = feed.CreateSubscription(typeof(Quote));
            var closeReturned = false;
            var lateCalls = 0;
            var inListener = 0;
            var calls = 0;
            sub.AddEventListener(_ =>
            {
                Interlocked.Increment(ref inListener);
                if (Volatile.Read(ref closeReturned))
                {
                    Interlocked.Increment(ref lateCalls);
                }

                Interlocked.Increment(ref calls);

                // Keeps a call in progress while Close runs.
                Thread.Sleep(5);
                Interlocked.Decrement(ref inListener);
            });
            sub.AddSymbols("A");
            using var stop = new CancellationTokenSource();
            var publishing = Task.Run(() =>
            {
                while (!stop.IsCancellationRequested)
                {
                    publisher.PublishEvents(new Quote("A"));
                    Thread.Sleep(1);
                }
            });

            Assert.That(() => Volatile.Read(ref calls), Is.GreaterThan(0).After(10000, 5));
            sub.Close();
            var inListenerAfterClose = Volatile.Read(ref inListener);
            Volatile.Write(ref closeReturned, true);
            Thread.Sleep(20);
            stop.Cancel();
            Assert.That(publishing.Wait(Timeout), Is.True);
            sub.Dispose();

            Assert.Multiple(() =>
            {
                Assert.That(inListenerAfterClose, Is.EqualTo(0), "Close returned during a listener call");
                Assert.That(lateCalls, Is.EqualTo(0), "A listener was called after Close");
            });
        }
    }

    [Test]
    public void CloseWaitsForAListenerCallInProgress()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var calls = 0;
        sub.AddEventListener(_ =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                entered.Set();
                release.Wait(Timeout);
            }
        });
        sub.AddSymbols("A");
        var publishing = Task.Run(() => endpoint.GetPublisher().PublishEvents(new Quote("A")));
        Assert.That(entered.Wait(Timeout), Is.True, "The listener was not called");

        var closing = Task.Run(sub.Close);

        Assert.That(closing.Wait(TimeSpan.FromMilliseconds(300)), Is.False, "Close returned during a listener call");
        release.Set();
        Assert.Multiple(() =>
        {
            Assert.That(closing.Wait(Timeout), Is.True, "Close did not return after the listener call");
            Assert.That(publishing.Wait(Timeout), Is.True);
        });
        endpoint.GetPublisher().PublishEvents(new Quote("A"));
        Thread.Sleep(100);
        Assert.That(calls, Is.EqualTo(1), "A listener was called after Close");
        sub.Dispose();
    }

    [Test]
    public void CloseFromAnEventListenerDoesNotDeadlock()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        var closed = 0;
        var closeReturned = false;
        sub.SubscriptionClosed += (_, _) => Interlocked.Increment(ref closed);
        sub.AddEventListener(_ =>
        {
            sub.Close();
            Volatile.Write(ref closeReturned, true);
        });
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(new Quote("A"));

        Assert.That(() => Volatile.Read(ref closeReturned), Is.True.After(10000, 10), "Close in a listener deadlocked");
        Assert.Multiple(() =>
        {
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(sub.IsClosed, Is.True);
        });
        sub.Dispose();
    }

    [Test]
    public void ConcurrentDisposeAndAddingHandlersNeverThrow()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var start = new Barrier(2);

        for (var i = 0; i < 200; ++i)
        {
            var sub = feed.CreateSubscription(typeof(Quote));
            var task = Task.Run(() =>
            {
                start.SignalAndWait();
                sub.Dispose();
            });

            start.SignalAndWait();
            Assert.DoesNotThrow(() =>
            {
                sub.SymbolsAdded += (_, _) => { };
                sub.SubscriptionClosed += (_, _) => { };
                sub.ConfigurationChanged += (_, _) => { };
                sub.AddEventListener(_ => { });
                _ = sub.IsClosed;
            });
            Assert.That(task.Wait(Timeout), Is.True, "Dispose deadlocked");
        }
    }

    [Test]
    public void ClosedSubscriptionIsNotRetainedByItsFeed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();

        var weak = CreateAndClose(feed);

        Assert.That(IsCollected(weak), Is.True, "The feed still references the closed subscription");
    }

    [Test]
    public void FinalizerRaisesNoEvents()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var closed = new StrongBox<int>(0);
        var weak = CreateWithoutClose(endpoint.GetFeed(), closed);

        // The closed endpoint no longer holds the subscription, which is then finalized without being closed.
        endpoint.Close();

        Assert.Multiple(() =>
        {
            Assert.That(IsCollected(weak), Is.True, "The subscription is still referenced");
            Assert.That(closed.Value, Is.EqualTo(0));
        });
    }

    [Test]
    public void RemovedHandlerIsNotRetained()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A");

        var weak = AddAndRemoveHandler(sub);

        Assert.That(IsCollected(weak), Is.True, "The removed handler is still referenced");
    }

    [Test]
    public void HandlerAddedConcurrentlyWithCloseIsNeverInvokedAfterCloseAndIsReleased()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var lateCalls = 0;
        var handlers = new List<WeakReference>();
        using var start = new Barrier(2);

        for (var i = 0; i < 200; ++i)
        {
            var sub = feed.CreateSubscription(typeof(Quote));
            sub.AddSymbols("A");
            var closeReturned = new StrongBox<bool>(false);
            var task = Task.Run(() =>
            {
                start.SignalAndWait();
                handlers.AddRange(AddRacingHandlers(sub, closeReturned, () => Interlocked.Increment(ref lateCalls)));
            });

            start.SignalAndWait();
            sub.Close();
            Volatile.Write(ref closeReturned.Value, true);

            Assert.That(task.Wait(Timeout), Is.True, "Adding a handler during Close deadlocked");
            sub.AddSymbols("B");
            sub.Dispose();
        }

        Assert.That(lateCalls, Is.EqualTo(0));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.That(handlers.Count(h => h.IsAlive), Is.EqualTo(0), "Handlers are still referenced after Close");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddAndRemoveHandler(DXFeedSubscription sub)
    {
        var target = new SymbolLog();
        sub.SymbolsAdded += target.Handler;
        Assert.That(target.All(), Is.EqualTo(new[] { "A" }));
        sub.SymbolsAdded -= target.Handler;
        return new WeakReference(target);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddHandlerAndDispose(DXFeedSubscription sub)
    {
        var target = new SymbolLog();
        sub.SymbolsAdded += target.Handler;
        sub.SubscriptionClosed += target.OnClosed;
        Assert.That(target.All(), Is.EqualTo(new[] { "A" }));
        sub.Dispose();
        Assert.That(target.Closed, Is.EqualTo(1));
        return new WeakReference(target);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddHandlerThatCloses(DXFeedSubscription sub)
    {
        var target = new SymbolLog();
        sub.SymbolsAdded += (_, _) => sub.Close();
        sub.SubscriptionClosed += target.OnClosed;
        return new WeakReference(target);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndClose(DXFeed feed)
    {
        var sub = feed.CreateSubscription(typeof(Quote));
        sub.AddEventListener(_ => { });
        sub.AddSymbols("A");
        sub.SymbolsAdded += (_, _) => { };
        sub.Close();
        return new WeakReference(sub);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateWithoutClose(DXFeed feed, StrongBox<int> closed)
    {
        var sub = feed.CreateSubscription(typeof(Quote));
        sub.AddEventListener(_ => { });
        sub.AddSymbols("A");

        // A handler roots the subscription until it is removed.
        EventHandler handler = (_, _) => Interlocked.Increment(ref closed.Value);
        sub.SubscriptionClosed += handler;
        sub.SubscriptionClosed -= handler;
        return new WeakReference(sub);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> AddRacingHandlers(
        DXFeedSubscription sub,
        StrongBox<bool> closeReturned,
        Action onLateCall)
    {
        var symbolsTarget = new LateCallDetector(closeReturned, onLateCall);
        var closedTarget = new LateCallDetector(closeReturned, onLateCall);
        sub.SymbolsAdded += symbolsTarget.OnSymbols;
        sub.SubscriptionClosed += closedTarget.OnClosed;
        return new List<WeakReference> { new(symbolsTarget), new(closedTarget) };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsCollected(WeakReference weak)
    {
        for (var i = 0; i < 10 && weak.IsAlive; ++i)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return !weak.IsAlive;
    }

    private sealed class SymbolLog
    {
        private readonly ConcurrentQueue<string[]> _batches = new();

        public void Handler(object? sender, SymbolsChangedEventArgs e) =>
            _batches.Enqueue(e.Symbols.Select(s => s.ToString()!).OrderBy(s => s, StringComparer.Ordinal).ToArray());

        public int Closed { get; private set; }

        public void OnClosed(object? sender, EventArgs e) =>
            ++Closed;

        public string[][] Batches() => _batches.ToArray();

        public string[] All() => _batches.SelectMany(b => b).ToArray();

        public void Clear()
        {
            while (_batches.TryDequeue(out _))
            {
            }
        }
    }

    private sealed class LateCallDetector
    {
        private readonly StrongBox<bool> _closeReturned;
        private readonly Action _onLateCall;

        public LateCallDetector(StrongBox<bool> closeReturned, Action onLateCall)
        {
            _closeReturned = closeReturned;
            _onLateCall = onLateCall;
        }

        public void OnSymbols(object? sender, SymbolsChangedEventArgs e) => Check();

        public void OnClosed(object? sender, EventArgs e) => Check();

        private void Check()
        {
            if (Volatile.Read(ref _closeReturned.Value))
            {
                _onLateCall();
            }
        }
    }
}
