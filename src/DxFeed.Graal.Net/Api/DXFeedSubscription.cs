// <copyright file="DXFeedSubscription.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Events;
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
    /// The number of callbacks (event listeners and change handlers) of all subscriptions on the current thread.
    /// A thread inside a callback neither waits for other callbacks nor releases a native listener.
    /// </summary>
    [ThreadStatic]
    private static int _callbackDepthOfThread;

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
    /// The native change listeners of the handlers of the change events, in the order they were added.
    /// </summary>
    private readonly List<ChangeListenerHandle> _changeListeners = new();

    /// <summary>
    /// The change listeners whose native addition is in progress. Their release belongs to
    /// <see cref="AddChangeHandler"/>: the native call still uses them, so <c>-=</c> and <see cref="Close"/> only
    /// deactivate them.
    /// </summary>
    private readonly List<ChangeListenerHandle> _addingChangeListeners = new();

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
    /// The number of callbacks of this subscription in progress on all threads.
    /// </summary>
    private int _callbacksInFlight;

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
    /// An exception thrown by a handler is written to <see cref="Console.Error"/> and does not stop other handlers.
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
        add => AddChangeHandler(ChangeListenerKind.SymbolsAdded, value);
        remove => RemoveChangeHandler(ChangeListenerKind.SymbolsAdded, value);
    }

    /// <summary>
    /// Occurs when symbols are removed from this subscription, including by <see cref="Clear"/> and
    /// <see cref="SetSymbols(IEnumerable{object})"/>.
    /// The sender is this subscription; <see cref="SymbolsChangedEventArgs.Symbols"/> holds the removed symbols.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked as those of <see cref="SymbolsAdded"/>: synchronously on the thread that changes the
    /// subscription, under the lock of the subscription. Do not block in a handler. An exception thrown by a handler
    /// is written to <see cref="Console.Error"/>. No handler is invoked after <see cref="Close"/> returns. A handler
    /// is referenced until it is removed or the subscription is closed.
    /// </remarks>
    public event EventHandler<SymbolsChangedEventArgs>? SymbolsRemoved
    {
        add => AddChangeHandler(ChangeListenerKind.SymbolsRemoved, value);
        remove => RemoveChangeHandler(ChangeListenerKind.SymbolsRemoved, value);
    }

    /// <summary>
    /// Occurs once when this subscription is closed by <see cref="Close"/> or <see cref="Dispose"/>.
    /// The sender is this subscription.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked synchronously on the thread that closes the subscription, before <see cref="Close"/>
    /// returns; then the handlers of all change events are removed. Removing a handler does not invoke it, and a
    /// handler added to a closed subscription is never invoked. The finalizer of a subscription that was not closed
    /// does not raise it. An exception thrown by a handler is written to <see cref="Console.Error"/>. A handler is
    /// referenced until it is removed or the subscription is closed.
    /// </remarks>
    public event EventHandler? SubscriptionClosed
    {
        add => AddChangeHandler(ChangeListenerKind.SubscriptionClosed, value);
        remove => RemoveChangeHandler(ChangeListenerKind.SubscriptionClosed, value);
    }

    /// <summary>
    /// Occurs when a non-functional setting of this subscription changes, such as <see cref="AggregationPeriod"/>.
    /// Setting the current value again does not raise it. The sender is this subscription.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked synchronously on the thread that changes the setting, under the lock of the
    /// subscription. Do not block in a handler. An exception thrown by a handler is written to
    /// <see cref="Console.Error"/>. No handler is invoked after <see cref="Close"/> returns. A handler is referenced
    /// until it is removed or the subscription is closed.
    /// </remarks>
    public event EventHandler? ConfigurationChanged
    {
        add => AddChangeHandler(ChangeListenerKind.ConfigurationChanged, value);
        remove => RemoveChangeHandler(ChangeListenerKind.ConfigurationChanged, value);
    }

    /// <summary>
    /// Gets or sets the aggregation period for data for this subscription instance.
    /// <br/>
    /// Setting a new aggregation period for data will only take effect on the next iteration of data notification.
    /// For example, if the current aggregation period is 5 seconds, and it is changed to 1 second, the next call to
    /// the next call to the retrieve method may take up to 5 seconds, after which the new aggregation period will
    /// take effect.
    /// </summary>
    public TimeSpan AggregationPeriod { get => GetAggregationPeriod(); set => SetAggregationPeriod(value); }

    /// <summary>
    /// Gets or sets the maximum number of events in the single notification of <see cref="DXFeedEventListener"/>.
    /// </summary>
    public int EventsBatchLimit { get => GetEventsBatchLimit(); set => SetEventsBatchLimit(value); }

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
    public void AddSymbols(params object[] symbols) =>
        _subscriptionNative.AddSymbols(symbols);

    /// <summary>
    /// Adds the specified collection of symbols to the set of subscribed symbols.
    /// All registered event listeners will receive update on the last events for all
    /// newly added symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    public void AddSymbols(IEnumerable<object> symbols) =>
        AddSymbols(symbols.ToArray());

    /// <summary>
    /// Removes the specified collection of symbols from the set of subscribed symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    public void RemoveSymbols(params object[] symbols) =>
        _subscriptionNative.RemoveSymbol(symbols);

    /// <summary>
    /// Removes the specified collection of symbols from the set of subscribed symbols.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    public void RemoveSymbols(IEnumerable<object> symbols) =>
        RemoveSymbols(symbols.ToArray());

    /// <summary>
    /// Gets a set of subscribed symbols. The resulting set maybe either a snapshot of the set of
    /// the subscribed symbols at the time of invocation or a weakly consistent view of the set.
    /// </summary>
    /// <returns>The collection of symbols.</returns>
    public ISet<object> GetSymbols() =>
        _subscriptionNative.GetSymbols();

    /// <summary>
    /// Changes the set of subscribed symbols so that it contains just the symbols from the specified collection.
    /// To conveniently set subscription for just one or few symbols you can use
    /// <see cref="SetSymbols(IEnumerable{object})"/>.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    public void SetSymbols(IEnumerable<object> symbols) =>
        _subscriptionNative.SetSymbols(symbols);

    /// <summary>
    /// Changes the set of subscribed symbols so that it contains just the symbols from the specified array.
    /// This is a convenience method to set subscription to one or few symbols at a time.
    /// </summary>
    /// <param name="symbols">The collection of symbols.</param>
    public void SetSymbols(params object[] symbols) =>
        _subscriptionNative.SetSymbols(symbols);

    /// <summary>
    /// Returns the aggregation period for data for this subscription instance.
    /// </summary>
    /// <returns>The aggregation period for data.</returns>
    public TimeSpan GetAggregationPeriod() =>
        _subscriptionNative.GetAggregationPeriod();

    /// <summary>
    /// Sets the aggregation period for data.
    /// This method sets a new aggregation period for data, which will only take effect on the next iteration of
    /// data notification. For example, if the current aggregation period is 5 seconds, and it is changed
    /// to 1 second, the next call to the next call to the retrieve method may take up to 5 seconds, after which
    /// the new aggregation period will take effect.
    /// </summary>
    /// <param name="aggregationPeriod">The new aggregation period for data.</param>
    public void SetAggregationPeriod(TimeSpan aggregationPeriod) =>
        _subscriptionNative.SetAggregationPeriod(aggregationPeriod);

    /// <summary>
    /// Clears the set of subscribed symbols.
    /// </summary>
    public void Clear() =>
        _subscriptionNative.Clear();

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

        List<ChangeListenerHandle> changeListeners;
        List<ChangeListenerHandle> releasable;
        List<DXFeed> feeds;
        lock (_stateLock)
        {
            _raisingClosed = false;
            changeListeners = new List<ChangeListenerHandle>(_changeListeners);
            _changeListeners.Clear();

            // AddChangeHandler releases the listeners whose native addition is in progress.
            releasable = changeListeners.FindAll(l => !ContainsSame(_addingChangeListeners, l));
            feeds = new List<DXFeed>(_feeds);
            _feeds.Clear();
        }

        ExitNative();

        foreach (var listener in changeListeners)
        {
            listener.Deactivate();
        }

        foreach (var feed in feeds)
        {
            feed.RemoveAttachedSubscription(this);
        }

        WaitForCallbacksOnOtherThreads();
        ReleaseChangeListenersOutsideCallbacks(releasable);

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
    public int GetEventsBatchLimit() =>
        _subscriptionNative.GetEventsBatchLimit();

    /// <summary>
    /// Sets maximum number of events in the single notification of <see cref="DXFeedEventListener"/>.
    /// Special cases are supported for constants <see cref="OptimalBatchLimit"/> and <see cref="MaxBatchLimit"/>.
    /// </summary>
    /// <param name="eventsBatchLimit">The notification events limit.</param>
    /// <exception cref="JavaException">if eventsBatchLimit &lt; 0 (see <see cref="OptimalBatchLimit"/> or <see cref="MaxBatchLimit"/>).</exception>
    public void SetEventsBatchLimit(int eventsBatchLimit) =>
        _subscriptionNative.SetEventsBatchLimit(eventsBatchLimit);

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
    /// Releases the native change listeners. On a thread inside a callback, it passes them to the thread pool, so that
    /// a listener is never released inside its own callback and the thread does not wait for other callbacks.
    /// </summary>
    /// <param name="changeListeners">The listeners, taken out of <see cref="_changeListeners"/> and deactivated.</param>
    private static void ReleaseChangeListenersOutsideCallbacks(List<ChangeListenerHandle> changeListeners)
    {
        if (changeListeners.Count == 0)
        {
            return;
        }

        if (_callbackDepthOfThread == 0)
        {
            ReleaseChangeListeners(changeListeners);
            return;
        }

        ThreadPool.QueueUserWorkItem(_ => ReleaseChangeListeners(changeListeners));
    }

    /// <summary>
    /// Releases the native change listeners. Must be called without <see cref="_stateLock"/>.
    /// </summary>
    /// <param name="changeListeners">The listeners.</param>
    private static void ReleaseChangeListeners(List<ChangeListenerHandle> changeListeners)
    {
        foreach (var listener in changeListeners)
        {
            try
            {
                listener.ReleaseAndFree();
            }
            catch (Exception e)
            {
                // ToDo Add log entry.
                Console.Error.WriteLine($"Exception when a subscription change listener is released: {e}");
            }
        }
    }

    /// <summary>
    /// Returns whether the list holds this very listener. <see cref="ChangeListenerHandle"/> compares by a native
    /// call, so lists of listeners are searched by reference.
    /// </summary>
    /// <param name="listeners">The list.</param>
    /// <param name="listener">The listener.</param>
    /// <returns><c>true</c> if the list holds the listener.</returns>
    private static bool ContainsSame(List<ChangeListenerHandle> listeners, ChangeListenerHandle listener) =>
        listeners.Exists(l => ReferenceEquals(l, listener));

    /// <summary>
    /// Removes this very listener from the list.
    /// </summary>
    /// <param name="listeners">The list.</param>
    /// <param name="listener">The listener.</param>
    /// <returns><c>true</c> if the list held the listener.</returns>
    private static bool RemoveSame(List<ChangeListenerHandle> listeners, ChangeListenerHandle listener)
    {
        var index = listeners.FindIndex(l => ReferenceEquals(l, listener));
        if (index < 0)
        {
            return false;
        }

        listeners.RemoveAt(index);
        return true;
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

    /// <summary>
    /// Starts a callback of a listener or a handler.
    /// </summary>
    /// <param name="kind">The kind of the change event, or <c>null</c> for an event listener.</param>
    /// <returns>
    /// <c>false</c> if the callback must be dropped: the subscription is closed (except the
    /// <see cref="SubscriptionClosed"/> notifications of its native close); then do not call
    /// <see cref="ExitCallback"/>.
    /// </returns>
    private bool TryEnterCallback(ChangeListenerKind? kind)
    {
        lock (_stateLock)
        {
            var allowed = kind == ChangeListenerKind.SubscriptionClosed ? _raisingClosed : !_closed;
            if (!allowed)
            {
                return false;
            }

            ++_callbacksInFlight;
        }

        ++_callbackDepthOfThread;
        return true;
    }

    /// <summary>
    /// Ends a callback started by <see cref="TryEnterCallback"/>.
    /// </summary>
    private void ExitCallback()
    {
        --_callbackDepthOfThread;
        lock (_stateLock)
        {
            if (--_callbacksInFlight == 0)
            {
                Monitor.PulseAll(_stateLock);
            }
        }
    }

    /// <summary>
    /// Waits for the callbacks of this subscription in progress, unless the current thread is inside a callback.
    /// Called after <see cref="_closed"/> is set, so no callback starts meanwhile.
    /// </summary>
    private void WaitForCallbacksOnOtherThreads()
    {
        if (_callbackDepthOfThread != 0)
        {
            return;
        }

        lock (_stateLock)
        {
            while (_callbacksInFlight > 0)
            {
                Monitor.Wait(_stateLock);
            }
        }
    }

    /// <summary>
    /// Adds a handler of a change event: creates its native listener, records it and adds it to the subscription.
    /// The listener is recorded before the native call, because the SDK notifies it of the existing symbols during
    /// that call and the handler may remove itself there. Does nothing on a closed subscription.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler; <c>null</c> is ignored.</param>
    private void AddChangeHandler(ChangeListenerKind kind, Delegate? handler)
    {
        if (handler == null || !TryEnterNative(true))
        {
            return;
        }

        try
        {
            var listener = ChangeListenerHandle.Create(kind, handler, CreateNotify(kind, handler));
            lock (_stateLock)
            {
                if (_closed)
                {
                    listener.Deactivate();
                    listener.ReleaseAndFree();
                    return;
                }

                _changeListeners.Add(listener);
                _addingChangeListeners.Add(listener);
            }

            var added = false;
            try
            {
                _subscriptionNative.AddChangeListener(listener);
                added = true;
            }
            finally
            {
                bool recorded;
                bool closed;
                lock (_stateLock)
                {
                    RemoveSame(_addingChangeListeners, listener);
                    if (added)
                    {
                        recorded = ContainsSame(_changeListeners, listener);
                    }
                    else
                    {
                        RemoveSame(_changeListeners, listener);
                        recorded = false;
                    }

                    closed = _closed;
                }

                // Otherwise the add failed, or -= or Close() took the listener during the native call and left its
                // release here.
                if (!recorded)
                {
                    RemoveAndReleaseAfterAdd(listener, added && !closed);
                }
            }
        }
        finally
        {
            ExitNative();
        }
    }

    /// <summary>
    /// Releases a listener that <c>-=</c> or <see cref="Close"/> took out during its native addition, or whose
    /// addition failed.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <param name="removeNatively">
    /// Whether to remove it from the open subscription first: <c>-=</c> took it before the SDK had it.
    /// Its <c>subscriptionClosed</c> notification is dropped.
    /// </param>
    private void RemoveAndReleaseAfterAdd(ChangeListenerHandle listener, bool removeNatively)
    {
        listener.Deactivate();
        try
        {
            if (removeNatively)
            {
                _subscriptionNative.RemoveChangeListener(listener);
            }
        }
        finally
        {
            ReleaseChangeListenersOutsideCallbacks(new List<ChangeListenerHandle> { listener });
        }
    }

    /// <summary>
    /// Removes the most recently added listener of the handler of a change event. The listener is deactivated before
    /// its native removal, so the <c>subscriptionClosed</c> notification of the removal does not reach the handler.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler; <c>null</c> is ignored.</param>
    private void RemoveChangeHandler(ChangeListenerKind kind, Delegate? handler)
    {
        if (handler == null)
        {
            return;
        }

        ChangeListenerHandle? listener = null;
        var adding = false;
        lock (_stateLock)
        {
            for (var i = _changeListeners.Count - 1; i >= 0; --i)
            {
                var candidate = _changeListeners[i];
                if (candidate.Kind == kind && candidate.Handler.Equals(handler))
                {
                    listener = candidate;
                    _changeListeners.RemoveAt(i);
                    adding = ContainsSame(_addingChangeListeners, candidate);
                    break;
                }
            }
        }

        if (listener == null)
        {
            return;
        }

        listener.Deactivate();

        // The native addition is in progress (a handler that removes itself during the replay of the existing
        // symbols): AddChangeHandler removes and releases the listener after it.
        if (adding)
        {
            return;
        }

        var useNative = TryEnterNative(true);
        try
        {
            if (useNative)
            {
                _subscriptionNative.RemoveChangeListener(listener);
            }
        }
        finally
        {
            if (useNative)
            {
                ExitNative();
            }

            ReleaseChangeListenersOutsideCallbacks(new List<ChangeListenerHandle> { listener });
        }
    }

    /// <summary>
    /// Creates the function that a native change listener calls to invoke the handler with this subscription as the
    /// sender.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler of the event.</param>
    /// <returns>The function.</returns>
    private Action<ISet<object>?> CreateNotify(ChangeListenerKind kind, Delegate handler)
    {
        Action<ISet<object>?> invoke;
        switch (kind)
        {
            case ChangeListenerKind.SymbolsAdded:
            case ChangeListenerKind.SymbolsRemoved:
                var symbolsHandler = (EventHandler<SymbolsChangedEventArgs>)handler;
                invoke = symbols => symbolsHandler(this, new SymbolsChangedEventArgs(symbols!));
                break;
            default:
                var eventHandler = (EventHandler)handler;
                invoke = _ => eventHandler(this, EventArgs.Empty);
                break;
        }

        return symbols =>
        {
            if (!TryEnterCallback(kind))
            {
                return;
            }

            try
            {
                invoke(symbols);
            }
            finally
            {
                ExitCallback();
            }
        };
    }

    /// <summary>
    /// Wrapper function over native event listener calls.
    /// </summary>
    /// <param name="thread">The current isolate thread. <b>Ignored</b>.</param>
    /// <param name="events">The pointer-to-pointer events (array of pointers to events).</param>
    /// <param name="userData">The pointer to user data.</param>
    private unsafe void EventListenerFuncWrapper(nint thread, ListNative<EventTypeNative>* events, nint userData)
    {
        // A batch that arrives after Close() is dropped.
        if (!TryEnterCallback(null))
        {
            return;
        }

        try
        {
            var eventList = EventMapper.FromNative(events);
            var listeners = _listeners;
            foreach (var listener in listeners)
            {
                listener(eventList);
            }
        }
        catch (Exception e)
        {
            // ToDo Add log entry.
            Console.Error.WriteLine($"Exception in {nameof(GetType)} event listener: {e}");
        }
        finally
        {
            ExitCallback();
        }
    }
}
