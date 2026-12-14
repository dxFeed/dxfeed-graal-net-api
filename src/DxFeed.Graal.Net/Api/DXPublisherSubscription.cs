// <copyright file="DXPublisherSubscription.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
/// An exception thrown by a handler is written to the log (<see cref="Logging"/>) and does not stop other handlers.
/// Adding a handler to a closed subscription does nothing. Adding the same handler twice invokes it twice;
/// <c>-=</c> removes one of them. A removed handler is not invoked by the notifications that start after <c>-=</c>
/// returns; a notification already in progress on another thread may still reach it.
/// </para>
/// <para>
/// A handler is referenced by the native library until it is removed or the endpoint is closed.
/// </para>
/// <para>
/// <see cref="DXEndpoint.Close"/> waits for the handlers in progress on other threads to return, also when it is
/// called from a handler or a listener: do not wait in a handler for a thread that may close the endpoint.
/// A handler of this subscription may close the endpoint itself.
/// </para>
/// </remarks>
public sealed class DXPublisherSubscription : IObservableSubscription
{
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
    /// The native change listeners of the handlers. Works under <see cref="_stateLock"/>.
    /// </summary>
    private readonly ChangeListenerRegistry _changeListeners;

    /// <summary>
    /// Whether <see cref="Close"/> has started: no callback starts after it and nothing can be added.
    /// Guarded by <see cref="_stateLock"/>.
    /// </summary>
    private bool _closed;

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
        _changeListeners = new ChangeListenerRegistry(
            _stateLock,
            this,
            () => _closed,
            _ => !_closed,
            TryEnterNative,
            ExitNative,
            listener => _handle!.AddChangeListener(listener),
            listener => _handle!.RemoveChangeListener(listener));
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
        add => _changeListeners.Add(ChangeListenerKind.SymbolsAdded, value);
        remove => _changeListeners.Remove(ChangeListenerKind.SymbolsAdded, value);
    }

    /// <summary>
    /// Occurs when the feeds unsubscribe from symbols.
    /// The sender is this subscription; <see cref="SymbolsChangedEventArgs.Symbols"/> holds the removed symbols.
    /// </summary>
    public event EventHandler<SymbolsChangedEventArgs>? SymbolsRemoved
    {
        add => _changeListeners.Add(ChangeListenerKind.SymbolsRemoved, value);
        remove => _changeListeners.Remove(ChangeListenerKind.SymbolsRemoved, value);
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
        add => _changeListeners.Add(ChangeListenerKind.SubscriptionClosed, value);
        remove => _changeListeners.Remove(ChangeListenerKind.SubscriptionClosed, value);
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
        ChangeListenerRegistry.DetachedListeners detached;
        lock (_stateLock)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            detached = _changeListeners.DetachAll();
        }

        _changeListeners.FinishClose(detached);

        // A native call in progress holds a reference to the handle (TryEnterNative): the release waits for it.
        _handle?.Dispose();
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
}
