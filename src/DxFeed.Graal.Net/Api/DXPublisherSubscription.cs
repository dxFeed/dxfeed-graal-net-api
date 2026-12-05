// <copyright file="DXPublisherSubscription.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Publisher;
using DxFeed.Graal.Net.Native.Subscription;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The subscription of a <see cref="DXPublisher"/> for one event type: the observable set of the symbols that the
/// feeds subscribe to. It is returned by <see cref="DXPublisher.GetSubscription"/>; a data provider uses it to publish
/// events only for the symbols its clients want.
/// <br/>
/// Porting the Java interface <c>com.dxfeed.api.osub.ObservableSubscription</c> as returned by
/// <c>DXPublisher.getSubscription</c>; the events <see cref="SymbolsAdded"/>, <see cref="SymbolsRemoved"/> and
/// <see cref="SubscriptionClosed"/> report what the <c>ObservableSubscriptionChangeListener</c> of the Java API does.
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/osub/ObservableSubscription.html">Javadoc</a>.
/// <br/>
/// The symbols are those of the feeds' subscriptions: a <see cref="string"/>, the <see cref="WildcardSymbol.All"/>
/// symbol for a subscription to all symbols, a <see cref="TimeSeriesSubscriptionSymbol"/> for a time series
/// subscription, an <see cref="IndexedEventSubscriptionSymbol"/> or a <see cref="Events.Candles.CandleSymbol"/>.
/// The same symbols may be reported as added again without a removal in between: it happens when the subscription
/// disappears, the cached data is lost and the subscription appears again. On each <see cref="SymbolsAdded"/> the data
/// provider is to publish the most recent events of the symbols with <see cref="DXPublisher.PublishEvents(IEventType[])"/>.
/// <br/>
/// The subscription is closed when the endpoint of the publisher is closed: then <see cref="SubscriptionClosed"/> is
/// raised once, before <see cref="DXEndpoint.Close"/> returns, and no handler is invoked after that.
/// </summary>
/// <remarks>
/// <para>
/// The handlers of the changes made by the feeds are invoked on a thread of the executor of the endpoint. The replay
/// of <c>+=</c> (see <see cref="SymbolsAdded"/>) runs on the thread that adds the handler, and
/// <see cref="SubscriptionClosed"/> on the thread that closes the endpoint, so either may run at the same time as
/// a notification of a change. A handler may publish events. Do not block in a handler.
/// </para>
/// <para>
/// An exception thrown by a handler is written to <see cref="Console.Error"/> and does not stop other handlers.
/// Adding a handler to a closed subscription does nothing. Adding the same handler twice invokes it twice;
/// <c>-=</c> removes one of them. A removed handler is not invoked by the notifications that start after <c>-=</c>
/// returns; a notification already in progress on another thread may still reach it.
/// </para>
/// <para>
/// A handler is referenced by the native library until it is removed or the endpoint is closed.
/// </para>
/// <para>
/// When <see cref="DXEndpoint.Close"/> is called from a handler of any publisher subscription, it does not wait for
/// the handlers in progress on other threads, which may still end after it returns.
/// </para>
/// </remarks>
public sealed class DXPublisherSubscription : IObservableSubscription
{
    /// <summary>
    /// The number of callbacks of publisher subscriptions on the current thread. A thread inside a callback neither
    /// waits for other callbacks nor releases a native listener.
    /// </summary>
    [ThreadStatic]
    private static int _callbackDepthOfThread;

    /// <summary>
    /// The native subscription, or <c>null</c> for a subscription created closed.
    /// </summary>
    private readonly ObservableSubscriptionHandle? _handle;

    private readonly ImmutableHashSet<Type> _eventTypes;

    /// <summary>
    /// Lock for the closed state and the change listeners. It is never held across a native call: the SDK calls the
    /// change listeners under its own lock of the subscription. <see cref="Close"/> waits on it for the callbacks in
    /// progress.
    /// </summary>
    private readonly object _stateLock = new();

    /// <summary>
    /// The native change listeners of the handlers, in the order they were added. Guarded by <see cref="_stateLock"/>.
    /// </summary>
    private readonly List<ChangeListenerHandle> _changeListeners = new();

    /// <summary>
    /// The change listeners whose native addition is in progress. Their release belongs to
    /// <see cref="AddChangeHandler"/>: the native call still uses them, so <c>-=</c> and <see cref="Close"/> only
    /// deactivate them. Guarded by <see cref="_stateLock"/>.
    /// </summary>
    private readonly List<ChangeListenerHandle> _addingChangeListeners = new();

    /// <summary>
    /// Whether <see cref="Close"/> has started: no callback starts after it and nothing can be added.
    /// Guarded by <see cref="_stateLock"/>.
    /// </summary>
    private bool _closed;

    /// <summary>
    /// The number of callbacks of this subscription in progress. Guarded by <see cref="_stateLock"/>.
    /// </summary>
    private int _callbacksInFlight;

    /// <summary>
    /// Initializes a new instance of the <see cref="DXPublisherSubscription"/> class.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <param name="handle">The native subscription, or <c>null</c> to create a closed subscription.</param>
    internal DXPublisherSubscription(Type eventType, ObservableSubscriptionHandle? handle)
    {
        _eventTypes = ImmutableHashSet.Create(eventType);
        _handle = handle;
        _closed = handle == null;
    }

    /// <summary>
    /// Occurs when the feeds subscribe to symbols.
    /// The sender is this subscription; <see cref="SymbolsChangedEventArgs.Symbols"/> holds the added symbols.
    /// </summary>
    /// <remarks>
    /// A handler added to an open subscription is first invoked with the symbols already subscribed, on the thread
    /// that adds it and before <c>+=</c> returns, if there are any; then with every change. Each handler gets this
    /// replay. The same symbols may be added again without a removal in between: publish their most recent events on
    /// every notification.
    /// </remarks>
    public event EventHandler<SymbolsChangedEventArgs>? SymbolsAdded
    {
        add => AddChangeHandler(ChangeListenerKind.SymbolsAdded, value);
        remove => RemoveChangeHandler(ChangeListenerKind.SymbolsAdded, value);
    }

    /// <summary>
    /// Occurs when the feeds unsubscribe from symbols.
    /// The sender is this subscription; <see cref="SymbolsChangedEventArgs.Symbols"/> holds the removed symbols.
    /// </summary>
    public event EventHandler<SymbolsChangedEventArgs>? SymbolsRemoved
    {
        add => AddChangeHandler(ChangeListenerKind.SymbolsRemoved, value);
        remove => RemoveChangeHandler(ChangeListenerKind.SymbolsRemoved, value);
    }

    /// <summary>
    /// Occurs once when this subscription is closed, that is, when the endpoint of the publisher is closed.
    /// The sender is this subscription.
    /// </summary>
    /// <remarks>
    /// The handlers are invoked on the thread that closes the endpoint, before <see cref="DXEndpoint.Close"/>
    /// returns; then the handlers of all events are removed. Removing a handler does not invoke it.
    /// </remarks>
    public event EventHandler? SubscriptionClosed
    {
        add => AddChangeHandler(ChangeListenerKind.SubscriptionClosed, value);
        remove => RemoveChangeHandler(ChangeListenerKind.SubscriptionClosed, value);
    }

    /// <summary>
    /// Gets a value indicating whether this subscription is closed: its endpoint is closed.
    /// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/osub/ObservableSubscription.html#isClosed--">Javadoc</a>.
    /// </summary>
    public bool IsClosed
    {
        get
        {
            if (!TryEnterNative())
            {
                return true;
            }

            try
            {
                return _handle!.IsSubscriptionClosed();
            }
            finally
            {
                ExitNative();
            }
        }
    }

    /// <summary>
    /// Gets the event types of this subscription: a read-only set with the event type that was passed to
    /// <see cref="DXPublisher.GetSubscription"/>.
    /// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/osub/ObservableSubscription.html#getEventTypes--">Javadoc</a>.
    /// </summary>
    /// <returns>The read-only set of the event types.</returns>
    public ISet<Type> GetEventTypes() =>
        _eventTypes;

    /// <summary>
    /// Gets a value indicating whether this subscription contains the event type.
    /// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/osub/ObservableSubscription.html#containsEventType-java.lang.Class-">Javadoc</a>.
    /// </summary>
    /// <param name="eventType">The event type.</param>
    /// <returns><c>true</c> if this subscription contains the event type.</returns>
    public bool IsContainsEventType(Type eventType) =>
        _eventTypes.Contains(eventType);

    /// <summary>
    /// Ends this subscription after the native close of its endpoint, which has raised <see cref="SubscriptionClosed"/>:
    /// stops the callbacks, waits for those in progress on other threads (unless the current thread is inside a
    /// callback), then releases the native listeners and the native subscription. Later calls do nothing.
    /// </summary>
    internal void Close()
    {
        List<ChangeListenerHandle> changeListeners;
        List<ChangeListenerHandle> releasable;
        lock (_stateLock)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            changeListeners = new List<ChangeListenerHandle>(_changeListeners);
            _changeListeners.Clear();

            // AddChangeHandler releases the listeners whose native addition is in progress.
            releasable = changeListeners.FindAll(l => !ContainsSame(_addingChangeListeners, l));
        }

        foreach (var listener in changeListeners)
        {
            listener.Deactivate();
        }

        WaitForCallbacksOnOtherThreads();
        ReleaseChangeListenersOutsideCallbacks(releasable);

        // A native call in progress holds a reference to the handle (TryEnterNative): the release waits for it.
        _handle?.Dispose();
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
    /// Starts a native call: takes a reference to the native handle, so that <see cref="Close"/> cannot release it
    /// during the call.
    /// </summary>
    /// <returns><c>false</c> if the subscription is closed; then do not call <see cref="ExitNative"/>.</returns>
    private bool TryEnterNative()
    {
        lock (_stateLock)
        {
            if (_closed || _handle == null)
            {
                return false;
            }

            var added = false;
            _handle.DangerousAddRef(ref added);
            return added;
        }
    }

    /// <summary>
    /// Ends a native call started by <see cref="TryEnterNative"/>.
    /// </summary>
    private void ExitNative() =>
        _handle!.DangerousRelease();

    /// <summary>
    /// Starts a callback, unless the subscription is closed.
    /// </summary>
    /// <returns><c>false</c> if the callback must be dropped; then do not call <see cref="ExitCallback"/>.</returns>
    private bool TryEnterCallback()
    {
        lock (_stateLock)
        {
            if (_closed)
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
    /// Creates the function that a native change listener calls: it invokes the handler through the callback gate.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler.</param>
    /// <returns>The function.</returns>
    private Action<ISet<object>?> CreateNotify(ChangeListenerKind kind, Delegate handler) =>
        symbols =>
        {
            if (!TryEnterCallback())
            {
                return;
            }

            try
            {
                if (kind == ChangeListenerKind.SubscriptionClosed)
                {
                    ((EventHandler)handler)(this, EventArgs.Empty);
                }
                else
                {
                    ((EventHandler<SymbolsChangedEventArgs>)handler)(
                        this,
                        new SymbolsChangedEventArgs(symbols ?? ImmutableHashSet<object>.Empty));
                }
            }
            finally
            {
                ExitCallback();
            }
        };

    /// <summary>
    /// Adds a handler of a change event: creates its native listener, records it and adds it to the subscription.
    /// The listener is recorded before the native call, because the SDK notifies it of the existing symbols during
    /// that call and the handler may remove itself there. Does nothing on a closed subscription.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler; <c>null</c> is ignored.</param>
    private void AddChangeHandler(ChangeListenerKind kind, Delegate? handler)
    {
        if (handler == null || !TryEnterNative())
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
                    listener.ReleaseAndFree();
                    return;
                }

                _changeListeners.Add(listener);
                _addingChangeListeners.Add(listener);
            }

            var added = false;
            try
            {
                _handle!.AddChangeListener(listener);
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
    /// addition failed. Called while <see cref="AddChangeHandler"/> holds the reference to the native handle.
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
                _handle!.RemoveChangeListener(listener);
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

        var useNative = TryEnterNative();
        try
        {
            if (useNative)
            {
                _handle!.RemoveChangeListener(listener);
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
}
