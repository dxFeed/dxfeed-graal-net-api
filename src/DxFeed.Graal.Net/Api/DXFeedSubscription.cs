// <copyright file="DXFeedSubscription.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Subscription;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Subscription for a set of symbols and event types.
/// This class is a wrapper for <see cref="SubscriptionNative"/>.
/// For more details see <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXFeedSubscription.html">Javadoc</a>.
/// <br/>
/// The events <see cref="SymbolsAdded"/>, <see cref="SymbolsRemoved"/>, <see cref="SubscriptionClosed"/> and
/// <see cref="ConfigurationChanged"/> report the changes of the subscription, as the
/// <c>ObservableSubscriptionChangeListener</c> of the Java API does.
/// <br/>
/// A subscription created by <see cref="DXFeed.CreateSubscription(Type[])"/> is attached to that feed; one created by
/// a constructor of this class is attached to none until <see cref="Attach"/> or
/// <see cref="DXFeed.AttachSubscription"/>. A subscription may be attached to several feeds, and each feed keeps it
/// alive until it is detached or closed.
/// <br/>
/// <see cref="DXFeedTimeSeriesSubscription"/>, created by <see cref="DXFeed.CreateTimeSeriesSubscription(Type[])"/>,
/// extends this class for time series events.
/// </summary>
/// <remarks>
/// The class is not sealed, as in the Java API. A derived class can add its own members and use the public members of
/// this class, for example to add symbols in its constructor, but it cannot change how the subscription works: no
/// member of this class is virtual. Its instances are compared by reference.
/// </remarks>
public class DXFeedSubscription : IObservableSubscription, IDisposable
{
    /// <summary>
    /// The optimal events' batch limit for single notification in <see cref="DXFeedEventListener"/>.
    /// </summary>
    public const int OptimalBatchLimit = 0;

    /// <summary>
    /// The maximum events' batch limit for single notification in <see cref="DXFeedEventListener"/>.
    /// </summary>
    public const int MaxBatchLimit = int.MaxValue;

    /// <summary>
    /// The event codes and exception types of the skipped events that cannot be mapped which have been reported
    /// already.
    /// </summary>
    private static readonly ConcurrentDictionary<(EventCodeNative, Type), bool> ReportedUnmappedEvents = new();

    /// <summary>
    /// Subscription native wrapper.
    /// </summary>
    private readonly SubscriptionNative _subscriptionNative;

    /// <summary>
    /// List of event types associated with this <see cref="DXFeedSubscription"/>.
    /// </summary>
    private readonly ISet<Type> _eventTypeSet;

    /// <summary>
    /// A delegate to pass to native code.
    /// </summary>
    private readonly EventListenerFunc _eventListenerFunc;

    /// <summary>
    /// Lock for listener list.
    /// </summary>
    private readonly object _listenersLock = new();

    /// <summary>
    /// Lock for the lifecycle state, the change listeners and the feeds. It is never held across a native call:
    /// the SDK calls the change listeners under its subscription lock. <see cref="Close"/> waits on it for the
    /// callbacks in progress.
    /// </summary>
    private readonly object _stateLock = new();

    /// <summary>
    /// The native change listeners of the handlers of the change events and the gate of the callbacks. Works under
    /// <see cref="_stateLock"/>.
    /// </summary>
    private readonly ChangeListenerRegistry _changeListeners;

    /// <summary>
    /// The feeds that this subscription is attached to and that hold it in their set of attached subscriptions: the
    /// record of the attachments, which is changed before the native attach or detach (see
    /// <see cref="FollowRecordNatively"/>). Guarded by <see cref="_stateLock"/>.
    /// </summary>
    private readonly List<DXFeed> _feeds = new();

    /// <summary>
    /// List of event listeners.
    /// </summary>
    private volatile ImmutableList<DXFeedEventListener> _listeners = ImmutableList.Create<DXFeedEventListener>();

    /// <summary>
    /// Whether <see cref="Close"/> has started: no callback starts after it, except the
    /// <see cref="SubscriptionClosed"/> notifications of the native close, and nothing can be added.
    /// </summary>
    private bool _closed;

    /// <summary>
    /// Whether <see cref="Close"/> is in the native close, which raises <see cref="SubscriptionClosed"/>.
    /// </summary>
    private bool _raisingClosed;

    /// <summary>
    /// Whether <see cref="Dispose"/> has requested the release of the native subscription.
    /// </summary>
    private bool _disposeRequested;

    /// <summary>
    /// The number of calls in progress that use the native subscription handle and must end before its release.
    /// </summary>
    private int _nativeUsers;

    /// <summary>
    /// Initializes a new instance of the <see cref="DXFeedSubscription"/> class for the given event types, which is
    /// <i>detached</i>: it receives no events until it is attached to a feed with <see cref="Attach"/> or
    /// <see cref="DXFeed.AttachSubscription"/>. Its event types cannot be changed later.
    /// </summary>
    /// <param name="eventTypes">
    /// The event types; each must implement <see cref="IEventType"/> and have <see cref="EventCodeAttribute"/>.
    /// Repeated types count once.
    /// </param>
    /// <exception cref="ArgumentNullException">If <paramref name="eventTypes"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="eventTypes"/> is empty or holds <c>null</c> or a type without
    /// <see cref="EventCodeAttribute"/>.
    /// </exception>
    public DXFeedSubscription(params Type[] eventTypes)
        : this((IEnumerable<Type>)eventTypes)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DXFeedSubscription"/> class for the given event types, which is
    /// <i>detached</i>: it receives no events until it is attached to a feed with <see cref="Attach"/> or
    /// <see cref="DXFeed.AttachSubscription"/>. Its event types cannot be changed later.
    /// </summary>
    /// <param name="eventTypes">
    /// The event types; each must implement <see cref="IEventType"/> and have <see cref="EventCodeAttribute"/>.
    /// Repeated types count once.
    /// </param>
    /// <exception cref="ArgumentNullException">If <paramref name="eventTypes"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="eventTypes"/> is empty or holds <c>null</c> or a type without
    /// <see cref="EventCodeAttribute"/>.
    /// </exception>
    public DXFeedSubscription(IEnumerable<Type> eventTypes)
        : this(CreateDetachedNative(eventTypes, out var eventTypeSet), eventTypeSet)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DXFeedSubscription"/> class with specified feed native
    /// for the given list of event types.
    /// </summary>
    /// <param name="subscriptionNative">The specified subscription native.</param>
    /// <param name="eventTypesSet">The list of event types.</param>
    internal unsafe DXFeedSubscription(SubscriptionNative subscriptionNative, ISet<Type> eventTypesSet)
    {
        _subscriptionNative = subscriptionNative;
        _eventTypeSet = eventTypesSet;
        _eventListenerFunc = EventListenerFuncWrapper;
        _changeListeners = new ChangeListenerRegistry(
            _stateLock,
            this,
            () => _closed,
            kind => kind == ChangeListenerKind.SubscriptionClosed ? _raisingClosed : !_closed,
            () => TryEnterNative(true),
            ExitNative,
            listener => _subscriptionNative.AddChangeListener(listener),
            listener => _subscriptionNative.RemoveChangeListener(listener));
    }

    /// <summary>
    /// Occurs when symbols are added to this subscription.
    /// A handler first receives the symbols that the subscription already has, if any, on the thread that adds the
    /// handler, before <c>+=</c> returns; then it receives every later addition, with no gap and no duplicate.
    /// The sender is this subscription; <see cref="SymbolsChangedEventArgs.Symbols"/> holds the added symbols.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The handlers are invoked synchronously on the thread that changes the subscription, while the native library
    /// holds the lock of the subscription, so the notifications of one subscription never run at the same time.
    /// Do not block in a handler and do not wait in it for another thread that changes this subscription:
    /// a handler may change the subscription itself or remove itself.
    /// </para>
    /// <para>
    /// An exception thrown by a handler is written to the log (<see cref="Logging"/>) and does not stop other handlers.
    /// Adding a handler to a closed subscription does nothing. Adding the same handler twice invokes it twice;
    /// <c>-=</c> removes one of them, and a removed handler is never invoked again. No handler is invoked after
    /// <see cref="Close"/> returns.
    /// </para>
    /// <para>
    /// A handler is referenced by the native library until it is removed or the subscription is closed,
    /// so a subscription with handlers is not garbage-collected before that.
    /// </para>
    /// </remarks>
    public event EventHandler<SymbolsChangedEventArgs>? SymbolsAdded
    {
        add => _changeListeners.Add(ChangeListenerKind.SymbolsAdded, value);
        remove => _changeListeners.Remove(ChangeListenerKind.SymbolsAdded, value);
    }

    /// <summary>
    /// Occurs when symbols are removed from this subscription, including by <see cref="Clear"/> and
    /// <see cref="SetSymbols(IEnumerable{object})"/>.
    /// The sender is this subscription; <see cref="SymbolsChangedEventArgs.Symbols"/> holds the removed symbols.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked as those of <see cref="SymbolsAdded"/>: synchronously on the thread that changes the
    /// subscription, under the lock of the subscription. Do not block in a handler. An exception thrown by a handler
    /// is written to the log (<see cref="Logging"/>). No handler is invoked after <see cref="Close"/> returns. A handler
    /// is referenced until it is removed or the subscription is closed.
    /// </remarks>
    public event EventHandler<SymbolsChangedEventArgs>? SymbolsRemoved
    {
        add => _changeListeners.Add(ChangeListenerKind.SymbolsRemoved, value);
        remove => _changeListeners.Remove(ChangeListenerKind.SymbolsRemoved, value);
    }

    /// <summary>
    /// Occurs once when this subscription is closed by <see cref="Close"/> or <see cref="Dispose"/>.
    /// The sender is this subscription.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked synchronously on the thread that closes the subscription, before <see cref="Close"/>
    /// returns; then the handlers of all change events are removed. Removing a handler does not invoke it, and a
    /// handler added to a closed subscription is never invoked. The finalizer of a subscription that was not closed
    /// does not raise it. An exception thrown by a handler is written to the log (<see cref="Logging"/>). A handler is
    /// referenced until it is removed or the subscription is closed.
    /// </remarks>
    public event EventHandler? SubscriptionClosed
    {
        add => _changeListeners.Add(ChangeListenerKind.SubscriptionClosed, value);
        remove => _changeListeners.Remove(ChangeListenerKind.SubscriptionClosed, value);
    }

    /// <summary>
    /// Occurs when a non-functional setting of this subscription changes, such as <see cref="AggregationPeriod"/>.
    /// Setting the current value again does not raise it. The sender is this subscription.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked synchronously on the thread that changes the setting, under the lock of the
    /// subscription. Do not block in a handler. An exception thrown by a handler is written to
    /// the log (<see cref="Logging"/>). No handler is invoked after <see cref="Close"/> returns. A handler is referenced
    /// until it is removed or the subscription is closed.
    /// </remarks>
    public event EventHandler? ConfigurationChanged
    {
        add => _changeListeners.Add(ChangeListenerKind.ConfigurationChanged, value);
        remove => _changeListeners.Remove(ChangeListenerKind.ConfigurationChanged, value);
    }

    /// <summary>
    /// Gets or sets the aggregation period for data for this subscription instance.
    /// <br/>
    /// Setting a new aggregation period for data will only take effect on the next iteration of data notification.
    /// For example, if the current aggregation period is 5 seconds, and it is changed to 1 second, the next call to
    /// the next call to the retrieve method may take up to 5 seconds, after which the new aggregation period will
    /// take effect.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public TimeSpan AggregationPeriod { get => GetAggregationPeriod(); set => SetAggregationPeriod(value); }

    /// <summary>
    /// Gets or sets the maximum number of events in the single notification of <see cref="DXFeedEventListener"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public int EventsBatchLimit { get => GetEventsBatchLimit(); set => SetEventsBatchLimit(value); }

    /// <summary>
    /// Gets the number of the events of this subscription that were dropped since it was created; see
    /// <see cref="GetTotalDroppedEvents"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public long TotalDroppedEvents =>
        GetTotalDroppedEvents();

    /// <inheritdoc/>
    public bool IsClosed
    {
        get
        {
            if (!TryEnterNative(true))
            {
                return true;
            }

            try
            {
                return _subscriptionNative.IsClosed();
            }
            finally
            {
                ExitNative();
            }
        }
    }

    /// <inheritdoc/>
    public ISet<Type> GetEventTypes() =>
        _eventTypeSet;

    /// <inheritdoc/>
    public bool IsContainsEventType(Type eventType) =>
        _eventTypeSet.Contains(eventType);

    /// <summary>
    /// Adds listener for events.
    /// Event lister can be added only when subscription is not producing any events.
    /// The subscription must be either empty (no symbols have been added).
    /// This method does nothing if this subscription is closed.
    /// </summary>
    /// <remarks>
    /// An exception thrown by a listener is written to the log (<see cref="Logging"/>) by its type and stack frames and
    /// does not stop the delivery of the batch to the other listeners. An event that this library cannot map, such
    /// as an event type of a newer native SDK, is skipped, the other events of its batch are delivered, and the first
    /// such event of each event code and exception type is written to the log (<see cref="Logging"/>).
    /// </remarks>
    /// <param name="listener">The event listener.</param>
    // ToDo Add method overload to pass IDXFeedEventListener.
    public void AddEventListener(DXFeedEventListener listener)
    {
        if (!TryEnterNative(true))
        {
            return;
        }

        try
        {
            lock (_listenersLock)
            {
                if (_listeners.IsEmpty)
                {
                    _subscriptionNative.SetEventListener(_eventListenerFunc);
                }

                _listeners = _listeners.Add(listener);
            }
        }
        finally
        {
            ExitNative();
        }
    }

    /// <summary>
    /// Removes listener for events.
    /// </summary>
    /// <param name="listener">The event listener.</param>
    // ToDo Add method overload to pass IDXFeedEventListener.
    public void RemoveEventListener(DXFeedEventListener listener)
    {
        // A closed subscription delivers no events: its native listener is released with the subscription.
        var useNative = TryEnterNative(true);
        try
        {
            lock (_listenersLock)
            {
                _listeners = _listeners.Remove(listener);

                if (_listeners.IsEmpty && useNative)
                {
                    _subscriptionNative.ClearEventListener();
                }
            }
        }
        finally
        {
            if (useNative)
            {
                ExitNative();
            }
        }
    }

    /// <summary>
    /// Adds the specified collection of symbols to the set of subscribed symbols.
    /// All registered event listeners will receive update on the last events for all
    /// newly added symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void AddSymbols(params object[] symbols) =>
        UseNative(native => native.AddSymbols(symbols));

    /// <summary>
    /// Adds the specified collection of symbols to the set of subscribed symbols.
    /// All registered event listeners will receive update on the last events for all
    /// newly added symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void AddSymbols(IEnumerable<object> symbols) =>
        AddSymbols(symbols.ToArray());

    /// <summary>
    /// Removes the specified collection of symbols from the set of subscribed symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void RemoveSymbols(params object[] symbols) =>
        UseNative(native => native.RemoveSymbol(symbols));

    /// <summary>
    /// Removes the specified collection of symbols from the set of subscribed symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void RemoveSymbols(IEnumerable<object> symbols) =>
        RemoveSymbols(symbols.ToArray());

    /// <summary>
    /// Gets a set of subscribed symbols. The resulting set maybe either a snapshot of the set of
    /// the subscribed symbols at the time of invocation or a weakly consistent view of the set.
    /// </summary>
    /// <returns>The collection of symbols.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public ISet<object> GetSymbols() =>
        UseNative(native => native.GetSymbols());

    /// <summary>
    /// Gets a set of the subscribed symbols as the change events (<see cref="SymbolsAdded"/>,
    /// <see cref="SymbolsRemoved"/>) report them: for a <see cref="DXFeedTimeSeriesSubscription"/> every symbol is
    /// wrapped in a <see cref="TimeSeriesSubscriptionSymbol"/> with the
    /// <see cref="DXFeedTimeSeriesSubscription.FromTime"/> of the subscription; for any other subscription the result
    /// is the same as of <see cref="GetSymbols"/>. The result is a snapshot of the symbols at the time of the call.
    /// </summary>
    /// <returns>The collection of the decorated symbols.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public ISet<object> GetDecoratedSymbols() =>
        UseNative(native => native.GetDecoratedSymbols());

    /// <summary>
    /// Changes the set of subscribed symbols so that it contains just the symbols from the specified collection.
    /// To conveniently set subscription for just one or few symbols you can use
    /// <see cref="SetSymbols(IEnumerable{object})"/>.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void SetSymbols(IEnumerable<object> symbols) =>
        UseNative(native => native.SetSymbols(symbols));

    /// <summary>
    /// Changes the set of subscribed symbols so that it contains just the symbols from the specified array.
    /// This is a convenience method to set subscription to one or few symbols at a time.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void SetSymbols(params object[] symbols) =>
        UseNative(native => native.SetSymbols(symbols));

    /// <summary>
    /// Returns the aggregation period for data for this subscription instance.
    /// </summary>
    /// <returns>The aggregation period for data.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public TimeSpan GetAggregationPeriod() =>
        UseNative(native => native.GetAggregationPeriod());

    /// <summary>
    /// Sets the aggregation period for data.
    /// This method sets a new aggregation period for data, which will only take effect on the next iteration of
    /// data notification. For example, if the current aggregation period is 5 seconds, and it is changed
    /// to 1 second, the next call to the next call to the retrieve method may take up to 5 seconds, after which
    /// the new aggregation period will take effect.
    /// </summary>
    /// <param name="aggregationPeriod">The new aggregation period for data.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void SetAggregationPeriod(TimeSpan aggregationPeriod) =>
        UseNative(native => native.SetAggregationPeriod(aggregationPeriod));

    /// <summary>
    /// Clears the set of subscribed symbols.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void Clear() =>
        UseNative(native => native.Clear());

    /// <summary>
    /// Closes this subscription and makes it <i>permanently</i> detached: this is the end of its life.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The first call closes the subscription natively, which detaches it from every feed, raises
    /// <see cref="SubscriptionClosed"/> once, then removes the handlers of all change events, and the feeds no longer
    /// keep it alive. Later calls, also concurrent ones, do nothing. The method is thread-safe.
    /// </para>
    /// <para>
    /// After the first call returns, no <see cref="DXFeedEventListener"/> and no handler of a change event of this
    /// subscription is invoked: the events that arrive later are dropped, and the method waits for the calls of the
    /// listeners and handlers in progress on other threads.
    /// </para>
    /// <para>
    /// The exception: called on a thread that is inside a listener or a handler of <b>any</b> subscription (not only
    /// this one), the method does not wait for the calls in progress on other threads, so it cannot deadlock; those
    /// calls may then still end after it returns. No call starts after it returns.
    /// </para>
    /// <para>
    /// On a closed subscription, adding a listener or a handler and attaching it to a feed do nothing.
    /// </para>
    /// </remarks>
    public void Close()
    {
        lock (_stateLock)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            _raisingClosed = true;

            // Dispose() releases the native subscription only after this native close.
            ++_nativeUsers;
        }

        Exception? error = null;
        try
        {
            // The SDK raises SubscriptionClosed through the active change listeners on this thread.
            _subscriptionNative.Close();
        }
        catch (Exception e)
        {
            error = e;
        }

        ChangeListenerRegistry.DetachedListeners changeListeners;
        List<DXFeed> feeds;
        lock (_stateLock)
        {
            _raisingClosed = false;
            changeListeners = _changeListeners.DetachAll();
            feeds = new List<DXFeed>(_feeds);
            _feeds.Clear();
        }

        ExitNative();

        foreach (var feed in feeds)
        {
            feed.RemoveAttachedSubscription(this);
        }

        _changeListeners.FinishClose(changeListeners);

        if (error != null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    /// <summary>
    /// Returns maximum number of events in the single notification of <see cref="DXFeedEventListener"/>.
    /// Special cases are supported for constants <see cref="OptimalBatchLimit"/> and <see cref="MaxBatchLimit"/>.
    /// </summary>
    /// <returns>The maximum number of events in the single notification.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public int GetEventsBatchLimit() =>
        UseNative(native => native.GetEventsBatchLimit());

    /// <summary>
    /// Sets maximum number of events in the single notification of <see cref="DXFeedEventListener"/>.
    /// Special cases are supported for constants <see cref="OptimalBatchLimit"/> and <see cref="MaxBatchLimit"/>.
    /// </summary>
    /// <param name="eventsBatchLimit">The notification events limit.</param>
    /// <exception cref="JavaException">if eventsBatchLimit &lt; 0 (see <see cref="OptimalBatchLimit"/> or <see cref="MaxBatchLimit"/>).</exception>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void SetEventsBatchLimit(int eventsBatchLimit) =>
        UseNative(native => native.SetEventsBatchLimit(eventsBatchLimit));

    /// <summary>
    /// Returns the executor that was set with <see cref="SetExecutor"/>.
    /// </summary>
    /// <returns>
    /// The executor, or <c>null</c> if none was set or it was reset: the event listeners are then called by the
    /// executor of the endpoint of the attached feed, or, for a subscription that has an <see cref="EventQueue"/>, by
    /// the polls of the queue.
    /// </returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public InPlaceExecutor? GetExecutor() =>
        UseNative(native => native.GetExecutor());

    /// <summary>
    /// Sets the executor that calls the <see cref="DXFeedEventListener"/>s of this subscription, instead of the
    /// executor of the endpoint (see <see cref="DXEndpoint.Builder.WithExecutor"/>). With an
    /// <see cref="InPlaceExecutor"/> the listeners of this subscription run only when
    /// <see cref="InPlaceExecutor.ProcessAllPendingTasks"/> is called, on the calling thread; the other subscriptions
    /// of the endpoint are not affected.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The subscription keeps a reference to the executor until another executor is set or the subscription is
    /// disposed. Do not dispose the executor while it is set: its pending notifications are not processed then. The
    /// handlers of the change events (<see cref="SymbolsAdded"/> and others) are not called by the executor.
    /// </para>
    /// <para>
    /// A subscription that has an <see cref="EventQueue"/> uses the executor of the queue for its whole life: this
    /// method fails for it. In turn, an <see cref="EventQueue"/> cannot be created for a subscription that has an
    /// executor.
    /// </para>
    /// </remarks>
    /// <param name="executor">The executor, or <c>null</c> to use the executor of the endpoint again.</param>
    /// <exception cref="ArgumentException">
    /// If the executor has no native executor (it was not created by <see cref="InPlaceExecutor.Create"/>).
    /// </exception>
    /// <exception cref="ObjectDisposedException">If the subscription or the executor is disposed.</exception>
    /// <exception cref="JavaException">
    /// With <c>java.lang.IllegalStateException</c> if the subscription has an <see cref="EventQueue"/>.
    /// </exception>
    public void SetExecutor(InPlaceExecutor? executor)
    {
        if (executor is { IsInvalid: true, IsClosed: false })
        {
            throw new ArgumentException("The executor has no native executor.", nameof(executor));
        }

        UseNative(native => native.SetExecutor(executor));
    }

    /// <summary>
    /// Returns the number of the events of this subscription that were dropped since it was created, because a
    /// buffer of the native library overflowed while the listeners (or the polls of an <see cref="EventQueue"/>) were
    /// slower than the feed. The number never decreases: compare it with an earlier value to detect a loss.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The lasting events (such as <c>Quote</c>, <c>Trade</c>, <c>Profile</c>) are conflated to the last event of each
    /// symbol and are not dropped; the other events (such as <c>TimeAndSale</c>, <c>Order</c>, <c>Candle</c>) are. For
    /// indexed and time series events a loss means that a state built from the earlier events (an order book, a list of
    /// candles) is incomplete: subscribe to the symbols again to get a new snapshot.
    /// </para>
    /// <para>
    /// The Java method is experimental (<c>@Experimental</c> in the Java API), so this method may change with it.
    /// </para>
    /// </remarks>
    /// <returns>The number of the dropped events.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public long GetTotalDroppedEvents() =>
        UseNative(native => native.GetTotalDroppedEvents());

    /// <summary>
    /// Returns the aggregation period that was applied to the events delivered to this subscription: the maximum of
    /// the period that the server applies (see <see cref="DXEndpoint.GetAggregationPeriodInfo"/>) and
    /// <see cref="AggregationPeriod"/>, as it was used when the events were delivered.
    /// </summary>
    /// <remarks>
    /// The value is informational and updates when the events are delivered: both bounds are <c>null</c> (unknown)
    /// until the first events arrive.
    /// </remarks>
    /// <returns>The applied aggregation period, or <see cref="TimePeriodInfo.Unknown"/>.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public TimePeriodInfo GetAggregationPeriodInfo() =>
        UseNative(native => native.GetAggregationPeriodInfo());

    /// <summary>
    /// Closes this subscription as <see cref="Close"/> does, raising <see cref="SubscriptionClosed"/> if it was not
    /// closed, and then releases its native resources. Later calls, also concurrent ones, do nothing.
    /// </summary>
    /// <remarks>
    /// As <see cref="Close"/>, called on a thread that is inside a listener or a handler of any subscription, it does
    /// not wait for the calls in progress on other threads, so they may still end after it returns.
    /// </remarks>
    public void Dispose()
    {
        try
        {
            Close();
        }
        finally
        {
            bool release;
            lock (_stateLock)
            {
                release = !_disposeRequested && _nativeUsers == 0;
                _disposeRequested = true;
            }

            // Otherwise the last call that uses the native subscription releases it (ExitNative).
            if (release)
            {
                _subscriptionNative.Dispose();
            }

            GC.SuppressFinalize(this);
        }
    }

    /// <summary>
    /// Attaches this subscription to the feed, as <see cref="DXFeed.AttachSubscription"/> does: from now on the feed
    /// delivers its events to this subscription and keeps it alive until it is detached or closed.
    /// Attaching to a feed that this subscription is attached to, or attaching a closed subscription, does nothing.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    public void Attach(DXFeed feed)
    {
        if (feed == null)
        {
            throw new ArgumentNullException(nameof(feed));
        }

        feed.AttachSubscription(this);
    }

    /// <summary>
    /// Detaches this subscription from the feed, as <see cref="DXFeed.DetachSubscription"/> does. The subscription
    /// keeps its symbols and listeners. Detaching from a feed that this subscription is not attached to does nothing.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    public void Detach(DXFeed feed)
    {
        if (feed == null)
        {
            throw new ArgumentNullException(nameof(feed));
        }

        feed.DetachSubscription(this);
    }

    /// <summary>
    /// Validates event types and collects them in a set.
    /// </summary>
    /// <param name="eventTypes">The event types.</param>
    /// <param name="paramName">The name of the parameter for the exceptions.</param>
    /// <returns>The set of the event types; not empty.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="eventTypes"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If it is empty or holds <c>null</c>.</exception>
    internal static ISet<Type> ToEventTypeSet(IEnumerable<Type>? eventTypes, string paramName)
    {
        if (eventTypes == null)
        {
            throw new ArgumentNullException(paramName);
        }

        var eventTypeSet = new HashSet<Type>();
        foreach (var eventType in eventTypes)
        {
            if (eventType == null)
            {
                throw new ArgumentException("The event types must not contain null.", paramName);
            }

            eventTypeSet.Add(eventType);
        }

        if (eventTypeSet.Count == 0)
        {
            throw new ArgumentException("At least one event type is required.", paramName);
        }

        return eventTypeSet;
    }

    internal SubscriptionNative GetNative() =>
        _subscriptionNative;

    /// <summary>
    /// Calls the native subscription, which is not released during the call.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <returns>The result of the call.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    internal T UseNative<T>(Func<SubscriptionNative, T> call)
    {
        var entered = TryEnterNative(false);
#if NET7_0_OR_GREATER
        ObjectDisposedException.ThrowIf(!entered, this);
#else
        if (!entered)
        {
            throw new ObjectDisposedException(GetType().FullName);
        }
#endif

        try
        {
            return call(_subscriptionNative);
        }
        finally
        {
            ExitNative();
        }
    }

    /// <summary>
    /// Calls the native subscription, which is not released during the call.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    internal void UseNative(Action<SubscriptionNative> call) =>
        UseNative<object?>(native =>
        {
            call(native);
            return null;
        });

    /// <summary>
    /// Attaches this subscription to the feed: records the attachment, then attaches natively. Does nothing if this
    /// subscription is closed, the attachment is recorded already or the endpoint of the feed is closed.
    /// </summary>
    /// <remarks>
    /// No lock is held during the native call, so a thread inside a callback, which may hold the native lock of a
    /// subscription, can call it without a deadlock. The record is the intended state and the native state follows it:
    /// see <see cref="FollowRecordNatively"/>.
    /// </remarks>
    /// <param name="feed">The feed.</param>
    internal void AttachTo(DXFeed feed)
    {
        if (!TryRecordAttachment(feed))
        {
            return;
        }

        FollowRecordNatively(feed, true, false);
    }

    /// <summary>
    /// Detaches this subscription from the feed: removes the record of the attachment, then detaches natively unless
    /// this subscription is closed (a closed subscription is detached from every feed natively).
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <param name="clear">Whether to clear the data that the feed has delivered (detach-and-clear).</param>
    internal void DetachFrom(DXFeed feed, bool clear)
    {
        RemoveFeed(feed);
        FollowRecordNatively(feed, false, clear);
    }

    /// <summary>
    /// Records that this subscription is attached to the feed: the feed holds it in its set of attached
    /// subscriptions until it is detached or <see cref="Close"/> removes it from there. Does nothing if this
    /// subscription is closed, the attachment is recorded already or the endpoint of the feed is closed.
    /// </summary>
    /// <param name="feed">The feed.</param>
    internal void RecordAttachment(DXFeed feed) =>
        TryRecordAttachment(feed);

    /// <summary>
    /// Removes the record of the attachment to the feed: the feed no longer holds this subscription.
    /// </summary>
    /// <param name="feed">The feed.</param>
    internal void RemoveFeed(DXFeed feed)
    {
        lock (_stateLock)
        {
            _feeds.Remove(feed);
            feed.RemoveAttachedSubscription(this);
        }
    }

    /// <summary>
    /// Wrapper function over native event listener calls. The events are mapped one by one: an event that cannot be
    /// mapped is skipped and the others are delivered. Each listener is called in its own <c>try/catch</c>, so a
    /// listener that throws does not stop the delivery of the batch to the others.
    /// </summary>
    /// <param name="thread">The current isolate thread. <b>Ignored</b>.</param>
    /// <param name="events">The pointer-to-pointer events (array of pointers to events).</param>
    /// <param name="userData">The pointer to user data.</param>
    internal unsafe void EventListenerFuncWrapper(nint thread, ListNative<EventTypeNative>* events, nint userData)
    {
        // A batch that arrives after Close() is dropped.
        if (!_changeListeners.TryEnterCallback(null))
        {
            return;
        }

        try
        {
            var eventList = EventMapper.FromNativeSkippingUnmapped(events, ReportUnmappedEvent);
            if (eventList.Count == 0 && events->Size > 0)
            {
                // Every event of the batch has been skipped.
                return;
            }

            var listeners = _listeners;
            foreach (var listener in listeners)
            {
                try
                {
                    listener(eventList);
                }
                catch (Exception e)
                {
                    LoginErrors.Write("Exception in a DXFeedSubscription event listener", e);
                }
            }
        }
        catch (Exception e)
        {
            LoginErrors.Write("Exception in the event delivery of a DXFeedSubscription", e);
        }
        finally
        {
            _changeListeners.ExitCallback();
        }
    }

    /// <summary>
    /// Creates the native subscription of a detached subscription.
    /// </summary>
    /// <param name="eventTypes">The event types.</param>
    /// <param name="eventTypeSet">The set of the event types.</param>
    /// <returns>The native subscription.</returns>
    private static SubscriptionNative CreateDetachedNative(IEnumerable<Type>? eventTypes, out ISet<Type> eventTypeSet)
    {
        eventTypeSet = ToEventTypeSet(eventTypes, nameof(eventTypes));
        var eventCodes = EventCodeAttribute.GetEventCodes(eventTypeSet.ToArray()).ToList();
        return eventCodes.Count == 1
            ? SubscriptionNative.CreateSubscription(eventCodes[0])
            : SubscriptionNative.CreateSubscription(eventCodes);
    }

    /// <summary>
    /// Reports an event that cannot be mapped, once per event code and exception type in the process: an SDK that
    /// sends an event type unknown to this library would otherwise write a line for each such event.
    /// </summary>
    /// <param name="eventCode">The event code of the event.</param>
    /// <param name="e">The exception of the mapping.</param>
    private static void ReportUnmappedEvent(EventCodeNative eventCode, Exception e)
    {
        if (ReportedUnmappedEvents.TryAdd((eventCode, e.GetType()), true))
        {
            LoginErrors.Write(
                $"A DXFeedSubscription skips the events that cannot be mapped (event code {(int)eventCode})",
                e);
        }
    }

    /// <summary>
    /// Adds the record of the attachment to the feed, unless this subscription is closed, the attachment is recorded
    /// already or the endpoint of the feed is closed.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <returns>Whether the record was added.</returns>
    private bool TryRecordAttachment(DXFeed feed)
    {
        lock (_stateLock)
        {
            if (_closed || _feeds.Contains(feed) || !feed.TryHoldSubscription(this))
            {
                return false;
            }

            _feeds.Add(feed);
            return true;
        }
    }

    /// <summary>
    /// Returns whether the attachment to the feed is recorded: this subscription is open and the feed holds it.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <returns><c>true</c> if the attachment is recorded.</returns>
    private bool IsAttachmentRecorded(DXFeed feed)
    {
        lock (_stateLock)
        {
            return !_closed && _feeds.Contains(feed) && feed.HoldsSubscription(this);
        }
    }

    /// <summary>
    /// Attaches this subscription to the feed natively or detaches it, then repeats the opposite native call while the
    /// record of the attachment, changed meanwhile by another thread, says otherwise.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="AttachTo"/> and <see cref="DetachFrom"/> change the record first, under <see cref="_stateLock"/>,
    /// and then call this method with no lock held. Concurrent calls may run their native calls in any order, but
    /// each of them checks the record after its native call, so the thread whose native call is the last one finds
    /// the record matching it; and a change of the record after that check is followed by a native call of the
    /// thread that made it. So when the calls end, the native attachment matches the record: the feed holds this
    /// subscription exactly when it is attached natively. A concurrent attach may still attach natively for a moment
    /// after a detach that removed its record has returned; it then undoes that itself.
    /// </para>
    /// <para>
    /// A closed subscription makes no native call: its native close detaches it from every feed, and
    /// <see cref="Close"/> removes its records. If the first native attach fails, the record is removed.
    /// </para>
    /// </remarks>
    /// <param name="feed">The feed.</param>
    /// <param name="attach">Whether to attach natively first; otherwise detach.</param>
    /// <param name="clear">Whether the first detach clears the data that the feed has delivered.</param>
    private void FollowRecordNatively(DXFeed feed, bool attach, bool clear)
    {
        var first = true;
        while (TryEnterNative(true))
        {
            try
            {
                if (attach)
                {
                    feed.GetNative().AttachSubscription(_subscriptionNative);
                }
                else if (clear)
                {
                    feed.GetNative().DetachSubscriptionAndClear(_subscriptionNative);
                }
                else
                {
                    feed.GetNative().DetachSubscription(_subscriptionNative);
                }
            }
            catch
            {
                if (first && attach)
                {
                    RemoveFeed(feed);
                }

                throw;
            }
            finally
            {
                ExitNative();
            }

            var recorded = IsAttachmentRecorded(feed);
            if (recorded == attach)
            {
                return;
            }

            attach = recorded;
            clear = false;
            first = false;
        }
    }

    /// <summary>
    /// Starts a call that uses the native subscription handle: the handle is not released before
    /// <see cref="ExitNative"/>.
    /// </summary>
    /// <param name="requireOpen">Whether the call must not start on a closed subscription.</param>
    /// <returns><c>false</c> if the call must not start; then do not call <see cref="ExitNative"/>.</returns>
    private bool TryEnterNative(bool requireOpen)
    {
        lock (_stateLock)
        {
            if (_disposeRequested || (requireOpen && _closed))
            {
                return false;
            }

            ++_nativeUsers;
            return true;
        }
    }

    /// <summary>
    /// Ends a call started by <see cref="TryEnterNative"/>. The last one after <see cref="Dispose"/> releases the
    /// native subscription.
    /// </summary>
    private void ExitNative()
    {
        bool release;
        lock (_stateLock)
        {
            release = --_nativeUsers == 0 && _disposeRequested;
        }

        if (release)
        {
            _subscriptionNative.Dispose();
        }
    }
}
