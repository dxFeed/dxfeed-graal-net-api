// <copyright file="EventQueue.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Feed;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// A queue of the events of one <see cref="DXFeedSubscription"/>: a thread of the application polls it with
/// <see cref="Poll"/> and gets the events as a list, instead of receiving them in a <see cref="DXFeedEventListener"/>
/// on a thread of the native library.
/// </summary>
/// <remarks>
/// <para>
/// <b>Creation.</b> Create the queue before symbols are added to a subscription that is attached to a feed: the
/// native library refuses it then. A detached subscription may already have symbols; add its event listeners before
/// the queue then. A subscription can have one queue only, and the subscription keeps the queue as the executor of
/// its events for its whole life, also after the queue is disposed.
/// </para>
/// <para>
/// <b>Delivery.</b> The native library takes the events from the buffers of the subscription only when a poll runs,
/// on the polling thread, so the queue keeps no copy of them. Until the next poll, the lasting events (such as
/// <c>Quote</c>, <c>Trade</c>, <c>Profile</c>) are conflated to the last event of each symbol; the other events (such
/// as <c>TimeAndSale</c>) wait in the buffer of the subscription, and when it is full the oldest ones are dropped.
/// The events keep their order. The event listeners of the subscription, if any, are called by the poll on the
/// polling thread; do not poll from such a listener, the poll fails then.
/// </para>
/// <para>
/// <b>Threads.</b> Any thread may poll; it is attached to the Graal isolate on its first call, and detached when it
/// exits. The polls of a queue wait for each other: poll from one thread, so that a snapshot of indexed or time-series
/// events is not split between threads.
/// </para>
/// <para>
/// <b>Closing.</b> The queue is closed when its subscription is closed or disposed, and when the queue is disposed:
/// a poll in progress returns <c>null</c> at once (or the events it has already taken), and so does every later poll
/// of a closed queue. Closing the endpoint alone neither closes the queue nor ends a poll. Tear down in this order:
/// <list type="number">
/// <item><description>close the subscription (<see cref="DXFeedSubscription.Close"/>): the poll in progress returns
/// <c>null</c>;</description></item>
/// <item><description>join the polling thread;</description></item>
/// <item><description>dispose the queue and the subscription;</description></item>
/// <item><description>close the endpoint (<see cref="DXEndpoint.CloseAndAwaitTermination"/>): while an open queue
/// holds events that no poll has returned, it waits for a poll, so close the queue first.</description></item>
/// </list>
/// </para>
/// <para>
/// The class is thread-safe. The queue references its subscription, so the subscription is not garbage-collected
/// before the queue.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// using var subscription = feed.CreateSubscription(typeof(Quote));
/// using var queue = new EventQueue(subscription);
/// subscription.AddSymbols("AAPL");
/// var poller = new Thread(() =>
/// {
///     while (queue.Poll(TimeSpan.FromMilliseconds(100), 4096) is { } events)
///     {
///         foreach (var e in events)
///         {
///             Console.WriteLine(e);
///         }
///     }
/// });
/// poller.Start();
/// // ...
/// subscription.Close();
/// poller.Join();
/// </code>
/// </example>
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "The name mirrors the event queue of the Graal Native SDK and of the other dxFeed APIs")]
public sealed class EventQueue : IDisposable
{
    private const string EventQueueSinceVersion = "3.13.0";

    /// <summary>
    /// The subscription of the queue, referenced so that its finalizer, which closes it, does not close the queue.
    /// </summary>
    private readonly DXFeedSubscription _subscription;

    private readonly EventQueueHandle _handle;

    /// <summary>
    /// Whether <see cref="Dispose"/> has been called: <c>1</c> after it, <c>0</c> before.
    /// </summary>
    private int _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventQueue"/> class bound to the subscription: the queue receives
    /// the events of the subscription, and is closed when the subscription is closed.
    /// </summary>
    /// <param name="subscription">The subscription; it must have no queue yet, and if it is attached to a feed,
    /// no symbols yet.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="subscription"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.13.0.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// With <c>java.lang.IllegalStateException</c> if the subscription already has a queue or an executor, or is
    /// attached to a feed and has symbols.
    /// </exception>
    public EventQueue(DXFeedSubscription subscription)
        : this(subscription, FeatureNative.Default)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EventQueue"/> class after checking the feature with the given
    /// feature check.
    /// </summary>
    /// <param name="subscription">The subscription.</param>
    /// <param name="features">The feature check of the native library.</param>
    internal unsafe EventQueue(DXFeedSubscription subscription, FeatureNative features)
    {
        if (subscription == null)
        {
            throw new ArgumentNullException(nameof(subscription));
        }

        features.Require(FeatureNative.EventQueue, EventQueueSinceVersion);
        _subscription = subscription;
        _handle = subscription.UseNative(native => EventQueueHandle.Create(native.GetHandle()));
    }

    /// <summary>
    /// Waits for the events of the subscription and returns them.
    /// </summary>
    /// <remarks>
    /// The poll returns as soon as events arrive, after it has taken the events that are already pending; a steady
    /// flow does not keep it from returning. It returns an empty list when no events arrive before the timeout, and
    /// <c>null</c> when the queue is closed, which happens when the subscription is closed: then the polling loop
    /// should end, since every later poll returns <c>null</c> at once.
    /// </remarks>
    /// <param name="timeout">How long to wait for events: <see cref="TimeSpan.Zero"/> returns at once,
    /// <see cref="Timeout.InfiniteTimeSpan"/> waits until events arrive or the queue is closed. A fraction of a
    /// millisecond is rounded up.</param>
    /// <param name="maxEvents">The number of events after which no more events are taken, <c>0</c> for no limit.
    /// The limit stops the retrieval but does not split a batch: the native library takes the events of the
    /// subscription in batches of up to <see cref="DXFeedSubscription.EventsBatchLimit"/> events and checks the limit
    /// between them, so the list may hold more events than the limit.</param>
    /// <returns>
    /// The events in the order of their arrival; an empty list if no events arrived before the timeout;
    /// <c>null</c> if the queue is closed.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="timeout"/> is negative and is not
    /// <see cref="Timeout.InfiniteTimeSpan"/>, or <paramref name="maxEvents"/> is negative.</exception>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the poll failed, for example when it is called from an
    /// event listener of the subscription, or when an event listener of the subscription failed during the poll; the
    /// events that the failed poll took are dropped.</exception>
    public IReadOnlyList<IEventType>? Poll(TimeSpan timeout, int maxEvents)
    {
        if (timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "The timeout must not be negative, except Timeout.InfiniteTimeSpan.");
        }

        if (maxEvents < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEvents), maxEvents, "The limit must not be negative.");
        }

        ThrowIfDisposed();
        return _handle.Poll(ToMilliseconds(timeout), maxEvents);
    }

    /// <summary>
    /// Closes the queue and releases its native resources: a poll in progress on another thread returns <c>null</c>
    /// (or the events it has already taken), and later calls of <see cref="Poll"/> throw
    /// <see cref="ObjectDisposedException"/>. The subscription stays open. Later calls of this method do nothing.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            // The close ends a poll in progress; the release waits for it, as the poll holds the handle.
            _handle.CloseQueue();
        }
        finally
        {
            _handle.Dispose();
            GC.KeepAlive(_subscription);
        }
    }

    private static long ToMilliseconds(TimeSpan timeout)
    {
        if (timeout == Timeout.InfiniteTimeSpan)
        {
            return -1;
        }

        var ticks = timeout.Ticks;
        var milliseconds = ticks / TimeSpan.TicksPerMillisecond;
        return ticks % TimeSpan.TicksPerMillisecond == 0 ? milliseconds : milliseconds + 1;
    }

    private void ThrowIfDisposed()
    {
        var disposed = Volatile.Read(ref _disposed) != 0;
#if NET7_0_OR_GREATER
        ObjectDisposedException.ThrowIf(disposed, this);
#else
        if (disposed)
        {
            throw new ObjectDisposedException(GetType().FullName);
        }
#endif
    }
}
