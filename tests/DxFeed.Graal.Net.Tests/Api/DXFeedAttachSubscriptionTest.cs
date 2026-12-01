// <copyright file="DXFeedAttachSubscriptionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.CompilerServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXFeedAttachSubscriptionTest
{
    private const int RaceIterations = 500;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void DetachedSubscriptionReceivesEventsOnlyAfterAttach()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new DXFeedSubscription(typeof(Quote));
        var log = new QuoteLog(sub);
        sub.AddSymbols("A");

        Assert.Multiple(() =>
        {
            Assert.That(IsSubscribed(feed, "A"), Is.False);
            Assert.That(feed.HoldsSubscription(sub), Is.False);
        });

        // Nobody is subscribed to A, so the feed drops this quote and has no value to replay on the attach.
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 1));
        feed.AttachSubscription(sub);

        Assert.Multiple(() =>
        {
            Assert.That(IsSubscribed(feed, "A"), Is.True);
            Assert.That(feed.HoldsSubscription(sub), Is.True);
        });

        endpoint.GetPublisher().PublishEvents(NewQuote("A", 2));
        log.WaitFor(2);
        Assert.That(log.Bids(), Is.EqualTo(new[] { 2.0 }));
    }

    [Test]
    public void DetachStopsDeliveryAndReattachResumesIt()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Quote));
        var log = new QuoteLog(sub);
        sub.AddSymbols("A");
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 1));
        log.WaitFor(1);

        sub.Detach(feed);

        Assert.Multiple(() =>
        {
            Assert.That(IsSubscribed(feed, "A"), Is.False);
            Assert.That(feed.HoldsSubscription(sub), Is.False);
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new[] { "A" }), "Detaching keeps the symbols");
        });

        endpoint.GetPublisher().PublishEvents(NewQuote("A", 2));
        sub.Attach(feed);
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 3));
        log.WaitFor(3);

        Assert.Multiple(() =>
        {
            Assert.That(log.Bids(), Is.EqualTo(new[] { 1.0, 3.0 }));
            Assert.That(feed.HoldsSubscription(sub), Is.True);
        });
    }

    [Test]
    public void DetachSubscriptionAndClearStopsDeliveryAndKeepsTheSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new DXFeedSubscription(typeof(Quote));
        var log = new QuoteLog(sub);
        sub.AddSymbols("A");
        feed.AttachSubscription(sub);
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 1));
        log.WaitFor(1);

        feed.DetachSubscriptionAndClear(sub);
        var subscribedAfterDetach = IsSubscribed(feed, "A");
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 2));

        // A second, attached subscription proves that the quote of bid 2 has been delivered.
        using var probe = feed.CreateSubscription(typeof(Quote));
        var probeLog = new QuoteLog(probe);
        probe.AddSymbols("A");
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 3));
        probeLog.WaitFor(3);

        Assert.Multiple(() =>
        {
            Assert.That(log.Bids(), Is.EqualTo(new[] { 1.0 }));
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new[] { "A" }));
            Assert.That(subscribedAfterDetach, Is.False);
            Assert.That(feed.HoldsSubscription(sub), Is.False);
        });
    }

    [Test]
    public void OneSubscriptionReceivesTheEventsOfTwoFeeds()
    {
        using var first = DXEndpoint.Create(LocalHub);
        using var second = DXEndpoint.Create(LocalHub);
        using var sub = new DXFeedSubscription(new List<Type> { typeof(Quote) });
        var log = new QuoteLog(sub);
        sub.AddSymbols("A");
        sub.Attach(first.GetFeed());
        sub.Attach(second.GetFeed());

        first.GetPublisher().PublishEvents(NewQuote("A", 1));
        log.WaitFor(1);
        second.GetPublisher().PublishEvents(NewQuote("A", 2));
        log.WaitFor(2);

        Assert.Multiple(() =>
        {
            Assert.That(log.Bids(), Is.EqualTo(new[] { 1.0, 2.0 }));
            Assert.That(first.GetFeed().HoldsSubscription(sub), Is.True);
            Assert.That(second.GetFeed().HoldsSubscription(sub), Is.True);
        });

        sub.Detach(first.GetFeed());

        Assert.Multiple(() =>
        {
            Assert.That(first.GetFeed().HoldsSubscription(sub), Is.False);
            Assert.That(second.GetFeed().HoldsSubscription(sub), Is.True);
            Assert.That(IsSubscribed(first.GetFeed(), "A"), Is.False);
            Assert.That(IsSubscribed(second.GetFeed(), "A"), Is.True);
        });
    }

    [Test]
    public void AttachingTwiceKeepsOneAttachment()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new DXFeedSubscription(typeof(Quote));
        var log = new QuoteLog(sub);
        sub.AddSymbols("A");

        feed.AttachSubscription(sub);
        feed.AttachSubscription(sub);
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 1));
        log.WaitFor(1);
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 2));
        log.WaitFor(2);

        Assert.That(log.Bids(), Is.EqualTo(new[] { 1.0, 2.0 }));

        // One detach undoes both attaches, as in Java.
        feed.DetachSubscription(sub);

        Assert.Multiple(() =>
        {
            Assert.That(IsSubscribed(feed, "A"), Is.False);
            Assert.That(feed.HoldsSubscription(sub), Is.False);
        });
    }

    [Test]
    public void AttachingAClosedSubscriptionAndDetachingANotAttachedOneDoNothing()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var closed = new DXFeedSubscription(typeof(Quote));
        closed.AddSymbols("A");
        closed.Close();
        var disposed = new DXFeedSubscription(typeof(Quote));
        disposed.Dispose();
        using var notAttached = new DXFeedSubscription(typeof(Quote));
        notAttached.AddSymbols("B");

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => feed.AttachSubscription(closed));
            Assert.DoesNotThrow(() => closed.Attach(feed));
            Assert.DoesNotThrow(() => feed.AttachSubscription(disposed));
            Assert.DoesNotThrow(() => feed.DetachSubscription(closed));
            Assert.DoesNotThrow(() => feed.DetachSubscriptionAndClear(disposed));
            Assert.DoesNotThrow(() => feed.DetachSubscription(notAttached));
            Assert.DoesNotThrow(() => notAttached.Detach(feed));
            Assert.DoesNotThrow(() => feed.DetachSubscriptionAndClear(notAttached));
        });

        Assert.Multiple(() =>
        {
            Assert.That(feed.HoldsSubscription(closed), Is.False);
            Assert.That(feed.HoldsSubscription(disposed), Is.False);
            Assert.That(feed.HoldsSubscription(notAttached), Is.False);
            Assert.That(IsSubscribed(feed, "A"), Is.False);
            Assert.That(IsSubscribed(feed, "B"), Is.False);
            Assert.That(notAttached.GetSymbols(), Is.EquivalentTo(new[] { "B" }));
        });
    }

    [Test]
    public void NativeAttachOfAClosedSubscriptionDoesNothing()
    {
        // The managed attach skips a closed subscription; this records what the native library does with one.
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new DXFeedSubscription(typeof(Quote));
        sub.AddSymbols("A");
        sub.Close();

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => feed.GetNative().AttachSubscription(sub.GetNative()));
            Assert.That(IsSubscribed(feed, "A"), Is.False);
        });
    }

    [Test]
    public void NullAndInvalidArgumentsThrow()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new DXFeedSubscription(typeof(Quote));

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => feed.AttachSubscription(null!));
            Assert.Throws<ArgumentNullException>(() => feed.DetachSubscription(null!));
            Assert.Throws<ArgumentNullException>(() => feed.DetachSubscriptionAndClear(null!));
            Assert.Throws<ArgumentNullException>(() => sub.Attach(null!));
            Assert.Throws<ArgumentNullException>(() => sub.Detach(null!));
            Assert.Throws<ArgumentNullException>(() => _ = new DXFeedSubscription((Type[])null!));
            Assert.Throws<ArgumentNullException>(() => _ = new DXFeedSubscription((IEnumerable<Type>)null!));
            Assert.Throws<ArgumentException>(() => _ = new DXFeedSubscription());
            Assert.Throws<ArgumentException>(() => _ = new DXFeedSubscription(new List<Type>()));
            Assert.Throws<ArgumentException>(() => _ = new DXFeedSubscription(typeof(string)));
            Assert.Throws<ArgumentException>(() => _ = new DXFeedSubscription(typeof(Quote), null!));
        });
    }

    [Test]
    public void ConstructedSubscriptionHasItsEventTypes()
    {
        using var sub = new DXFeedSubscription(typeof(Quote), typeof(Trade), typeof(Quote));

        Assert.Multiple(() =>
        {
            Assert.That(sub.GetEventTypes(), Is.EquivalentTo(new[] { typeof(Quote), typeof(Trade) }));
            Assert.That(sub.IsContainsEventType(typeof(Trade)), Is.True);
            Assert.That(sub.IsClosed, Is.False);
        });

        sub.AddSymbols("A", "B");
        Assert.That(sub.GetSymbols(), Is.EquivalentTo(new[] { "A", "B" }));
    }

    [Test]
    public void DerivedSubscriptionCanBeAttached()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new QuoteSubscription("A");
        var log = new QuoteLog(sub);

        sub.Attach(feed);
        endpoint.GetPublisher().PublishEvents(NewQuote("A", 1));
        log.WaitFor(1);

        Assert.That(log.Bids(), Is.EqualTo(new[] { 1.0 }));
    }

    [Test]
    public void FeedKeepsAnAttachedSubscriptionAliveUntilItIsDetached()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();

        var weak = CreateAndAttach(feed);

        Assert.That(IsCollected(weak), Is.False, "The feed must keep its attached subscription");

        Detach(feed, weak);

        Assert.That(IsCollected(weak), Is.True, "The feed still references the detached subscription");
    }

    [Test]
    public void ClosedSubscriptionIsReleasedByEveryFeed()
    {
        using var first = DXEndpoint.Create(LocalHub);
        using var second = DXEndpoint.Create(LocalHub);

        var weak = CreateAttachToBothAndClose(first.GetFeed(), second.GetFeed());

        Assert.Multiple(() =>
        {
            Assert.That(IsSubscribed(first.GetFeed(), "A"), Is.False);
            Assert.That(IsSubscribed(second.GetFeed(), "A"), Is.False);
            Assert.That(IsCollected(weak), Is.True, "A feed still references the closed subscription");
        });
    }

    [Test]
    public void FeedOfAClosedEndpointDoesNotHoldSubscriptions()
    {
        var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var attached = new DXFeedSubscription(typeof(Quote));
        feed.AttachSubscription(attached);
        using var late = new DXFeedSubscription(typeof(Quote));

        endpoint.Close();

        Assert.Multiple(() =>
        {
            Assert.That(feed.HoldsSubscription(attached), Is.False);
            Assert.DoesNotThrow(() => feed.AttachSubscription(late));
            Assert.That(feed.HoldsSubscription(late), Is.False);
            Assert.DoesNotThrow(() => feed.DetachSubscription(attached));
        });
    }

    [Test]
    public void ConcurrentAttachAndDetachKeepTheFeedConsistent()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = new DXFeedSubscription(typeof(Quote));
        sub.AddSymbols("A");
        using var start = new Barrier(2);
        var attachedAtEnd = 0;
        var detachedAtEnd = 0;

        for (var i = 0; i < RaceIterations; ++i)
        {
            var attach = Task.Run(() =>
            {
                start.SignalAndWait(Timeout);
                feed.AttachSubscription(sub);
            });
            var detach = Task.Run(() =>
            {
                start.SignalAndWait(Timeout);
                feed.DetachSubscription(sub);
            });
            Assert.That(Task.WaitAll(new[] { attach, detach }, Timeout), Is.True);

            var held = feed.HoldsSubscription(sub);
            Assert.That(IsSubscribed(feed, "A"), Is.EqualTo(held), $"Iteration {i}: native and managed differ");
            if (held)
            {
                ++attachedAtEnd;
                feed.DetachSubscription(sub);
            }
            else
            {
                ++detachedAtEnd;
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(attachedAtEnd, Is.GreaterThan(0), "Detach never ran before Attach");
            Assert.That(detachedAtEnd, Is.GreaterThan(0), "Attach never ran before Detach");
        });
    }

    [Test]
    public void ConcurrentAttachAndCloseNeverLeaveAClosedSubscriptionInTheFeed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var start = new Barrier(2);
        var heldAtClose = 0;
        var notHeldAtClose = 0;

        for (var i = 0; i < RaceIterations; ++i)
        {
            using var sub = new DXFeedSubscription(typeof(Quote));
            sub.AddSymbols("A");

            // The native close raises SubscriptionClosed before the feeds release the subscription: it shows whether
            // the attach got there first.
            sub.SubscriptionClosed += (_, _) =>
            {
                if (feed.HoldsSubscription(sub))
                {
                    ++heldAtClose;
                }
                else
                {
                    ++notHeldAtClose;
                }
            };
            var attach = Task.Run(() =>
            {
                start.SignalAndWait(Timeout);
                feed.AttachSubscription(sub);
            });
            var delay = (i % 50) * 400;
            var close = Task.Run(() =>
            {
                start.SignalAndWait(Timeout);

                // A swept delay lets the attach win in some iterations: it takes longer than setting the closed flag.
                Thread.SpinWait(delay);
                sub.Close();
            });
            Assert.That(Task.WaitAll(new[] { attach, close }, Timeout), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(feed.HoldsSubscription(sub), Is.False, $"Iteration {i}: the feed holds a closed one");
                Assert.That(IsSubscribed(feed, "A"), Is.False, $"Iteration {i}: a closed one is attached");
            });
        }

        Assert.Multiple(() =>
        {
            Assert.That(heldAtClose, Is.GreaterThan(0), "Close never ran after Attach");
            Assert.That(notHeldAtClose, Is.GreaterThan(0), "Close never ran before Attach");
        });
    }

    private static Quote NewQuote(string symbol, double bid) =>
        new(symbol) { BidPrice = bid };

    private static bool IsSubscribed(DXFeed feed, string symbol) =>
        feed.GetLasEventIfSubscribed<Quote>(symbol) != null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndAttach(DXFeed feed)
    {
        var sub = new DXFeedSubscription(typeof(Quote));
        sub.AddEventListener(_ => { });
        sub.AddSymbols("A");
        feed.AttachSubscription(sub);
        return new WeakReference(sub);
    }

    // Unoptimized (tier 0) code keeps a temporary reference alive to the end of the method, so the strong reference
    // must stay in a method of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Detach(DXFeed feed, WeakReference weak) =>
        feed.DetachSubscription((DXFeedSubscription)weak.Target!);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAttachToBothAndClose(DXFeed first, DXFeed second)
    {
        var sub = new DXFeedSubscription(typeof(Quote));
        sub.AddEventListener(_ => { });
        sub.AddSymbols("A");
        sub.Attach(first);
        second.AttachSubscription(sub);
        sub.Close();
        return new WeakReference(sub);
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

    private sealed class QuoteSubscription : DXFeedSubscription
    {
        public QuoteSubscription(string symbol)
            : base(typeof(Quote)) =>
            AddSymbols(symbol);
    }

    /// <summary>
    /// The bid prices of the received quotes, in the order of arrival.
    /// </summary>
    private sealed class QuoteLog
    {
        private readonly List<double> _bids = new();

        public QuoteLog(DXFeedSubscription sub) =>
            sub.AddEventListener(OnEvents);

        public double[] Bids()
        {
            lock (_bids)
            {
                return _bids.ToArray();
            }
        }

        /// <summary>
        /// Waits until a quote with the bid arrives (NaN matches an empty quote).
        /// </summary>
        public void WaitFor(double bid)
        {
            var deadline = DateTime.UtcNow + Timeout;
            lock (_bids)
            {
                while (!_bids.Exists(b => b.Equals(bid)))
                {
                    var left = deadline - DateTime.UtcNow;
                    Assert.That(left > TimeSpan.Zero && Monitor.Wait(_bids, left), Is.True, $"No quote {bid}");
                }
            }
        }

        private void OnEvents(IEnumerable<IEventType> events)
        {
            lock (_bids)
            {
                _bids.AddRange(events.OfType<Quote>().Select(q => q.BidPrice));
                Monitor.PulseAll(_bids);
            }
        }
    }
}
