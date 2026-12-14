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
using DxFeed.Graal.Net.Utils;
using Microsoft.Win32.SafeHandles;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// A queue of the events of subscriptions: a thread of the application polls it with <see cref="Poll"/> or
/// <see cref="PollTagged"/> and gets the events as a list, instead of receiving them in a
/// <see cref="DXFeedEventListener"/> on a thread of the native library.
/// </summary>
/// <remarks>
/// <para>
/// <b>Bound and shared queues.</b> The constructor creates a queue bound to one subscription: the queue is closed when
/// the subscription is closed, and nothing else can be attached to it. <see cref="CreateShared()"/> creates a shared
/// queue, and <see cref="Attach"/> attaches subscriptions to it, each with a tag of the application's choice (tags need
/// not be unique); <see cref="PollTagged"/> returns each event with the tag of its subscription, so one thread serves
/// many subscriptions and tells them apart. A subscription leaves a shared queue only by being closed: the queue stays
/// open then, and the events of the subscription that no poll has taken yet are discarded, as are its later events.
/// </para>
/// <para>
/// <b>Creation.</b> Create the queue, or attach the subscription, before symbols are added to a subscription that is
/// attached to a feed: the native library refuses it then. A detached subscription may already have symbols; add its
/// event listeners before the queue then. A subscription can have one queue only, and no executor
/// (<see cref="DXFeedSubscription.SetExecutor"/>); the subscription keeps the queue as the executor of its events for
/// its whole life, also after the queue is disposed.
/// </para>
/// <para>
/// <b>Delivery.</b> The native library takes the events from the buffers of the subscription only when a poll runs,
/// on the polling thread, so the queue keeps no copy of them. Until the next poll, the lasting events (such as
/// <c>Quote</c>, <c>Trade</c>, <c>Profile</c>) are conflated to the last event of each symbol; the other events (such
/// as <c>TimeAndSale</c>) wait in the buffer of the subscription, and when it is full the oldest ones are dropped
/// (<see cref="GetDroppedEvents"/> counts them).
/// The events keep their order. The event listeners of the subscription, if any, are called by the poll on the
/// polling thread; do not poll from such a listener, the poll fails then.
/// </para>
/// <para>
/// <b>Threads.</b> Any thread may poll; it is attached to the Graal isolate on its first call, and detached when it
/// exits. The polls of a queue wait for each other: poll from one thread, so that a snapshot of indexed or time-series
/// events is not split between threads.
/// </para>
/// <para>
/// <b>Closing.</b> A bound queue is closed when its subscription is closed or disposed; any queue is closed when it is
/// disposed: a poll in progress returns <c>null</c> at once (or the events it has already taken), and so does every
/// later poll of a closed queue. Closing the endpoint alone neither closes the queue nor ends a poll. Tear down a bound
/// queue in this order (a shared queue: dispose the queue first, then join the polling thread, then dispose the
/// subscriptions and close the endpoints):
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
/// <b>Ready signal (experimental).</b> A host with an event loop of its own (a UI toolkit, a game engine) can give the
/// queue an OS object with <see cref="SetReadySignal(EventWaitHandle)"/> on Windows or
/// <see cref="SetReadySignal(int)"/> on Linux and macOS: the native library makes the object ready whenever the queue
/// has work, and the loop waits for it together with its other sources and polls with <see cref="TimeSpan.Zero"/> on
/// its own thread, so no thread waits in a poll. Reset the object before the poll, so that a signal sent during the
/// poll is not lost: an <see cref="AutoResetEvent"/> resets itself. A signal without events is possible; its poll
/// returns an empty list.
/// </para>
/// <para>
/// The class is thread-safe. The queue references its subscriptions, so they are not garbage-collected before the
/// queue; a shared queue drops the closed ones when a subscription is attached.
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
/// A shared queue serves several subscriptions on one thread:
/// <code>
/// using var quotes = feed.CreateSubscription(typeof(Quote));
/// using var trades = feed.CreateSubscription(typeof(Trade));
/// using var queue = EventQueue.CreateShared();
/// queue.Attach(quotes, 1);
/// queue.Attach(trades, 2);
/// quotes.AddSymbols("AAPL");
/// trades.AddSymbols("AAPL");
/// while (queue.PollTagged(TimeSpan.FromMilliseconds(100), 4096) is { } events)
/// {
///     foreach (var (e, tag) in events)
///     {
///         Console.WriteLine($"{tag}: {e}");
///     }
/// }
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
    /// The kinds of the ready signal (<c>dxfg_v4_ready_signal_kind_t</c>).
    /// </summary>
    private const int ReadySignalNone = 0;

    private const int ReadySignalFileDescriptor = 1;

    private const int ReadySignalWindowsEvent = 2;

    /// <summary>
    /// The subscriptions of the queue, referenced so that their finalizers, which close them, do not close a bound queue
    /// or silently stop the events of a shared one. Guarded by itself.
    /// </summary>
    private readonly List<DXFeedSubscription> _subscriptions = new();

    private readonly EventQueueHandle _handle;

    private readonly FeatureNative _features;

    /// <summary>
    /// Whether the queue is shared (<see cref="CreateShared()"/>), not bound to one subscription.
    /// </summary>
    private readonly bool _shared;

    /// <summary>
    /// Guards <see cref="_readySignal"/> and orders the changes of the ready signal with <see cref="Dispose"/>.
    /// </summary>
    private readonly object _readySignalLock = new();

    /// <summary>
    /// The Windows event that the native library may signal, with a reference added so that it is not closed while
    /// the library may write to it; <c>null</c> if the queue has no such signal.
    /// </summary>
    private SafeWaitHandle? _readySignal;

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
        _features = features;
        _subscriptions.Add(subscription);
        _handle = subscription.UseNative(native => EventQueueHandle.Create(native.GetHandle()));
    }

    private EventQueue(EventQueueHandle handle, FeatureNative features)
    {
        _handle = handle;
        _features = features;
        _shared = true;
    }

    /// <summary>
    /// Gets the number of the events of the subscriptions of this queue that were lost. See
    /// <see cref="GetDroppedEvents"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    public long DroppedEvents => GetDroppedEvents();

    /// <summary>
    /// Creates a shared queue with no subscription: attach subscriptions with <see cref="Attach"/>. A queue with
    /// nothing attached stays open, and its polls wait as usual.
    /// </summary>
    /// <returns>The new queue.</returns>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.13.0.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public static EventQueue CreateShared() =>
        CreateShared(FeatureNative.Default);

    /// <summary>
    /// Attaches the subscription to this shared queue: its events go to the polls of the queue, with the tag in
    /// <see cref="PollTagged"/>.
    /// </summary>
    /// <remarks>
    /// Attach the subscription before symbols are added to it if it is attached to a feed; a detached subscription
    /// may already have symbols, but add its event listeners before attaching it then. The subscription of any
    /// endpoint may be attached. It leaves the queue only by being closed: the queue stays open, and the events of the
    /// subscription that no poll has taken yet are discarded. A closed subscription, or a subscription attached to a
    /// closed queue, is attached as left: its events are discarded.
    /// </remarks>
    /// <param name="subscription">The subscription; it must have no queue and no executor yet, and if it is attached
    /// to a feed, no symbols yet.</param>
    /// <param name="tag">The tag of the events of the subscription in <see cref="PollTagged"/>; need not be unique.
    /// </param>
    /// <exception cref="ArgumentNullException">If <paramref name="subscription"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">If the queue is bound to one subscription (created by the
    /// constructor), not shared.</exception>
    /// <exception cref="ObjectDisposedException">If the queue or the subscription is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// With <c>java.lang.IllegalStateException</c> if the subscription already has a queue or an executor, or is
    /// attached to a feed and has symbols.
    /// </exception>
    public unsafe void Attach(DXFeedSubscription subscription, long tag)
    {
        if (subscription == null)
        {
            throw new ArgumentNullException(nameof(subscription));
        }

        if (!_shared)
        {
            throw new InvalidOperationException(
                "The queue is bound to one subscription; create a shared queue with EventQueue.CreateShared().");
        }

        ThrowIfDisposed();
        subscription.UseNative(native => _handle.Attach(native.GetHandle(), tag));
        lock (_subscriptions)
        {
            _subscriptions.RemoveAll(attached => attached.IsClosed);
            _subscriptions.Add(subscription);
        }
    }

    /// <summary>
    /// Waits for the events of the subscriptions and returns them, without their tags.
    /// </summary>
    /// <remarks>
    /// The poll returns as soon as events arrive, after it has taken the events that are already pending; a steady
    /// flow does not keep it from returning. It returns an empty list when no events arrive before the timeout or
    /// when <see cref="WakeUp"/> wakes it up, and <c>null</c> when the queue is closed, which happens when the
    /// subscription of a bound queue is closed and when the queue is disposed during the poll: then the polling loop
    /// should end, since every later poll returns <c>null</c> at once, or throws <see cref="ObjectDisposedException"/>
    /// once the queue is disposed. Closing a subscription of a shared queue does not close the queue.
    /// </remarks>
    /// <param name="timeout">How long to wait for events: <see cref="TimeSpan.Zero"/> returns at once,
    /// <see cref="Timeout.InfiniteTimeSpan"/> waits until events arrive or the queue is closed. A fraction of a
    /// millisecond is rounded up.</param>
    /// <param name="maxEvents">The number of events after which no more events are taken, <c>0</c> for no limit.
    /// The limit stops the retrieval but does not split a batch: the native library takes the events of the
    /// subscription in batches of up to <see cref="DXFeedSubscription.EventsBatchLimit"/> events and checks the limit
    /// between them, so the list may hold more events than the limit.</param>
    /// <returns>
    /// The events in the order of their arrival; an empty list if no events arrived before the timeout or the poll
    /// was woken up; <c>null</c> if the queue is closed.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="timeout"/> is negative and is not
    /// <see cref="Timeout.InfiniteTimeSpan"/>, or <paramref name="maxEvents"/> is negative.</exception>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the poll failed, for example when it is called from an
    /// event listener of the subscription, or when an event listener of the subscription failed during the poll; the
    /// events that the failed poll took are dropped.</exception>
    public IReadOnlyList<IEventType>? Poll(TimeSpan timeout, int maxEvents)
    {
        ValidatePollArguments(timeout, maxEvents);
        ThrowIfDisposed();
        return _handle.Poll(ToMilliseconds(timeout), maxEvents);
    }

    /// <summary>
    /// Waits for the events of the subscriptions and returns them, each with the tag of its subscription.
    /// </summary>
    /// <remarks>
    /// The poll works as <see cref="Poll"/> and has the same results; each event also has the tag given to
    /// <see cref="Attach"/> for its subscription, <c>0</c> for a queue bound to one subscription. The events of one
    /// subscription keep their order.
    /// </remarks>
    /// <param name="timeout">How long to wait for events, as in <see cref="Poll"/>.</param>
    /// <param name="maxEvents">The number of events after which no more events are taken, <c>0</c> for no limit, as
    /// in <see cref="Poll"/>.</param>
    /// <returns>
    /// The events with their tags in the order of their arrival; an empty list if no events arrived before the timeout;
    /// <c>null</c> if the queue is closed.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="timeout"/> is negative and is not
    /// <see cref="Timeout.InfiniteTimeSpan"/>, or <paramref name="maxEvents"/> is negative.</exception>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.13.0.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the poll failed, as in <see cref="Poll"/>.</exception>
    public IReadOnlyList<TaggedEvent>? PollTagged(TimeSpan timeout, int maxEvents)
    {
        ValidatePollArguments(timeout, maxEvents);
        ThrowIfDisposed();
        _features.Require(FeatureNative.SharedEventQueue, EventQueueSinceVersion);
        return _handle.PollTagged(ToMilliseconds(timeout), maxEvents);
    }

    /// <summary>
    /// Returns the number of the events of the subscriptions of this queue that were lost: the events that the native
    /// library dropped from the buffers of the subscriptions as of the last poll (see
    /// <see cref="DXFeedSubscription.GetTotalDroppedEvents"/>; the last number for a closed subscription), plus the
    /// events that the queue dropped itself (the events of a closed subscription or of a closed queue, and a batch that
    /// failed to convert). The number never decreases.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Compare the number after each poll with its earlier value: if it grew, events were lost before the events that
    /// the poll returned. For indexed and time series events (such as <c>Order</c>, <c>Candle</c>) the state built
    /// from the earlier events is then incomplete: subscribe to the symbols again, or wait for the next snapshot.
    /// </para>
    /// <para>
    /// The number is one for the whole queue: to tell which subscription lost events, compare
    /// <see cref="DXFeedSubscription.GetTotalDroppedEvents"/> of each.
    /// </para>
    /// </remarks>
    /// <returns>The number of the dropped events.</returns>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    public long GetDroppedEvents()
    {
        ThrowIfDisposed();
        return _handle.GetDroppedEvents();
    }

    /// <summary>
    /// Makes the poll in progress, or the next poll if none is in progress, return an empty list at once (a poll that
    /// has events returns them instead). The wake-up is used by one poll: several calls before a poll wake up one poll.
    /// </summary>
    /// <remarks>
    /// Use it to stop a thread that polls with a long or infinite timeout without closing the queue: set a flag that
    /// the polling loop checks, then call this method.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    public void WakeUp()
    {
        ThrowIfDisposed();
        _handle.WakeUp();
    }

    /// <summary>
    /// Sets the Windows event that the native library signals whenever the queue has work: events, a wake-up or the
    /// close. Replaces the previous ready signal of the queue.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The queue signals when it gets work while it is armed, and the signal disarms it; each poll arms it again and
    /// signals at once if work remains, so no work is left without a signal. If work is pending when the signal is
    /// set, it is signalled before the method returns. After the event becomes signalled, make one poll with
    /// <see cref="TimeSpan.Zero"/>; a manual-reset event must be reset before that poll. The close of the queue
    /// signals once more: after the subscription of a bound queue is closed, the poll returns <c>null</c>; after
    /// <see cref="Dispose"/>, which the host calls itself, the loop should stop without a poll, since the poll throws
    /// <see cref="ObjectDisposedException"/>.
    /// </para>
    /// <para>
    /// The event stays owned by the caller and must allow the native library to set it (an event opened by name
    /// needs the right to modify its state). The queue keeps a reference to its handle, so that disposing the event
    /// does not close the handle while the native library may signal it: the reference is released when the signal
    /// is replaced or cleared (<see cref="ClearReadySignal"/>) and when the queue is disposed, so a queue that is
    /// never disposed keeps the handle open.
    /// </para>
    /// </remarks>
    /// <param name="readySignal">The event, for example an <see cref="AutoResetEvent"/>.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="readySignal"/> is <c>null</c>.</exception>
    /// <exception cref="PlatformNotSupportedException">If the process does not run on Windows: use
    /// <see cref="SetReadySignal(int)"/> there.</exception>
    /// <exception cref="ObjectDisposedException">If the queue or the event is disposed.</exception>
    /// <exception cref="NotSupportedException">If the native library does not support the ready signal for this API.
    /// </exception>
    /// <exception cref="ArgumentException">If the native library refused the handle; the inner exception is the
    /// <see cref="Native.ErrorHandling.JavaException"/>.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed otherwise.</exception>
    [Experimental(ExperimentalApi.DiagnosticId, UrlFormat = ExperimentalApi.UrlFormat)]
    public void SetReadySignal(EventWaitHandle readySignal)
    {
        if (readySignal == null)
        {
            throw new ArgumentNullException(nameof(readySignal));
        }

        if (!PlatformUtils.IsWindows)
        {
            throw new PlatformNotSupportedException(
                "A wait handle is a ready signal on Windows only; give a file descriptor on Linux and macOS.");
        }

        var handle = readySignal.SafeWaitHandle;
        lock (_readySignalLock)
        {
            ThrowIfDisposed();
            _features.RequireExperimental(FeatureNative.EventQueueReadySignal, EventQueueSinceVersion);
            var added = false;
            handle.DangerousAddRef(ref added);
            try
            {
                _handle.SetReadySignal(ReadySignalWindowsEvent, handle.DangerousGetHandle().ToInt64());
            }
            catch
            {
                handle.DangerousRelease();
                throw;
            }

            ReleaseReadySignal();
            _readySignal = handle;
        }
    }

    /// <summary>
    /// Sets the file descriptor that the native library makes readable whenever the queue has work: events, a wake-up
    /// or the close. Replaces the previous ready signal of the queue.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The descriptor is an <c>eventfd</c> (Linux) or the write end of a pipe; it must be non-blocking and open for
    /// writing, and the native library writes the 8 bytes of the value 1 to it. Reset it before each poll: read the 8
    /// bytes of an <c>eventfd</c> once, read a pipe until it is empty. The rules of signalling are those of
    /// <see cref="SetReadySignal(EventWaitHandle)"/>.
    /// </para>
    /// <para>
    /// The descriptor stays owned by the caller, and the queue does not track it: close it only after the signal is
    /// replaced or cleared (<see cref="ClearReadySignal"/>), the queue is disposed, or a poll has returned <c>null</c>
    /// (the subscription of a bound queue is closed);
    /// otherwise the native library may write to a closed or reused descriptor. Keep the read end of a pipe open as
    /// long.
    /// </para>
    /// </remarks>
    /// <param name="fileDescriptor">The file descriptor.</param>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="fileDescriptor"/> is negative.</exception>
    /// <exception cref="PlatformNotSupportedException">If the process runs on Windows: use
    /// <see cref="SetReadySignal(EventWaitHandle)"/> there.</exception>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    /// <exception cref="NotSupportedException">If the native library does not support the ready signal for this API.
    /// </exception>
    /// <exception cref="ArgumentException">If the native library refused the descriptor because it is closed,
    /// blocking or not open for writing; the inner exception is the <see cref="Native.ErrorHandling.JavaException"/>.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed otherwise.</exception>
    [Experimental(ExperimentalApi.DiagnosticId, UrlFormat = ExperimentalApi.UrlFormat)]
    public void SetReadySignal(int fileDescriptor)
    {
        if (fileDescriptor < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fileDescriptor),
                fileDescriptor,
                "The file descriptor must not be negative.");
        }

        if (PlatformUtils.IsWindows)
        {
            throw new PlatformNotSupportedException(
                "A file descriptor is a ready signal on Linux and macOS only; give an EventWaitHandle on Windows.");
        }

        lock (_readySignalLock)
        {
            ThrowIfDisposed();
            _features.RequireExperimental(FeatureNative.EventQueueReadySignal, EventQueueSinceVersion);
            _handle.SetReadySignal(ReadySignalFileDescriptor, fileDescriptor);
            ReleaseReadySignal();
        }
    }

    /// <summary>
    /// Removes the ready signal of the queue: once the method returns, the native library no longer writes to the
    /// object, and the caller may close it. Does nothing to a queue without a signal.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the queue is disposed.</exception>
    /// <exception cref="NotSupportedException">If the native library does not support the ready signal for this API.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    [Experimental(ExperimentalApi.DiagnosticId, UrlFormat = ExperimentalApi.UrlFormat)]
    public void ClearReadySignal()
    {
        lock (_readySignalLock)
        {
            ThrowIfDisposed();
            _features.RequireExperimental(FeatureNative.EventQueueReadySignal, EventQueueSinceVersion);
            _handle.SetReadySignal(ReadySignalNone, 0);
            ReleaseReadySignal();
        }
    }

    /// <summary>
    /// Closes the queue and releases its native resources: a poll in progress on another thread returns <c>null</c>
    /// (or the events it has already taken), and later calls of <see cref="Poll"/> throw
    /// <see cref="ObjectDisposedException"/>. The subscriptions stay open; the later events of the subscriptions of a
    /// shared queue are discarded. The close signals the ready signal once more, and then the native library no longer
    /// writes to it. Later calls of this method do nothing.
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

            // Once the close has returned, the native library no longer writes to the ready signal. If the close
            // failed, the reference is kept, so that the handle of the event is never reused while it may be written.
            lock (_readySignalLock)
            {
                ReleaseReadySignal();
            }
        }
        finally
        {
            _handle.Dispose();
        }
    }

    /// <summary>
    /// Creates a shared queue after checking the feature with the given feature check.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns>The new queue.</returns>
    internal static EventQueue CreateShared(FeatureNative features)
    {
        features.Require(FeatureNative.SharedEventQueue, EventQueueSinceVersion);
        return new EventQueue(EventQueueHandle.CreateShared(), features);
    }

    private static void ValidatePollArguments(TimeSpan timeout, int maxEvents)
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

    /// <summary>
    /// Releases the reference to the Windows event of the ready signal, if any. Called under
    /// <see cref="_readySignalLock"/> once the native library no longer writes to the event.
    /// </summary>
    private void ReleaseReadySignal()
    {
        _readySignal?.DangerousRelease();
        _readySignal = null;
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
