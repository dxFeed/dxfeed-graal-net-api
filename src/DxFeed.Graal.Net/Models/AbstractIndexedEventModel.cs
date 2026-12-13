// <copyright file="AbstractIndexedEventModel.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// The base class of the list models of indexed events, <see cref="IndexedEventModel{TE}"/> and
/// <see cref="TimeSeriesEventModel{TE}"/>: a subscription for one symbol and the ordered list of its events,
/// the managed port of the Java <c>com.dxfeed.model.AbstractIndexedEventModel</c>.
///
/// <para>The model keeps the events ordered by the <see cref="IndexedEventSource.Id">source id</see> and then by the
/// <see cref="IIndexedEvent.Index"/>, one event for each source and index. It applies the
/// <see cref="EventFlags">event flags</see> as the Java model does: the events of a snapshot or of a pending
/// transaction are held back until the snapshot ends (<see cref="EventFlags.SnapshotEnd"/> or
/// <see cref="EventFlags.SnapshotSnip"/>) or the transaction ends, a complete snapshot replaces all previous events of
/// its source, an event with <see cref="EventFlags.RemoveEvent"/> removes the event with its index, and the events
/// kept in the list have their flags cleared. Events whose <see cref="IEventType.EventSymbol"/> differs from the
/// symbol of the model, or whose source differs from the subscribed source, are ignored, so the events left over from a
/// previous symbol or source never reach the list.</para>
///
/// <para>The model is created detached: set the symbol and <see cref="Attach"/> it to a feed to start receiving
/// events. A new subscription (another symbol, source or from-time) clears the list.</para>
///
/// <h3>Resource management</h3>
///
/// <para>An attached model is held by its feed until it is detached or disposed. <see cref="Dispose()"/> makes the model
/// permanently detached from all feeds and removes its handlers; the list keeps its last events.</para>
///
/// <h3>Threads and locks</h3>
///
/// <para>This class is thread-safe. The <see cref="EventsChanged"/> handlers are called after the lock of the model is
/// released, on the thread that delivers the events of the feed or on the thread that changed the model (a new symbol,
/// size limit), and they are never called concurrently: while a handler runs, the changes made on other threads do not
/// wait for it; the thread of the handler reports them when the handler returns. Each call carries the list as it is
/// at that moment, so the calls follow the changes in order, and changes made while a handler runs are reported
/// together by the next call. A handler may call the methods of this model, <see cref="Dispose()"/> included, and may
/// wait for other threads that read or change it, but not for a thread that disposes it: <see cref="Dispose()"/>
/// waits for the handler. A handler that changes the model gets its next call after it returns, not inside the
/// change. A handler removed while a call is in progress may still get that call. A slow handler delays only the
/// calls of this model, not its readers; the thread that calls the handlers does it until no change is left.</para>
/// </summary>
/// <typeparam name="TE">The type of the events.</typeparam>
public abstract class AbstractIndexedEventModel<TE> : IDisposable
    where TE : class, IIndexedEvent
{
    private readonly object _syncRoot = new();
    private readonly DXFeedSubscription _subscription;

    // A state for each source, ordered by the source id; typically one or very few.
    private readonly SortedList<int, SourceState> _sources = new();
    private object? _subscriptionSymbol;
    private string? _expectedEventSymbol;
    private int? _expectedSourceId;
    private int _sizeLimit = int.MaxValue;
    private bool _disposed;
    private bool _changed;
    private Thread? _deliveringThread;
    private EventHandler<EventModelChangedEventArgs<TE>>? _eventsChanged;

    private protected AbstractIndexedEventModel(DXFeed? feed)
    {
        _subscription = new DXFeedSubscription(typeof(TE));
        _subscription.AddEventListener(ProcessEvents);
        if (feed != null)
        {
            _subscription.Attach(feed);
        }
    }

    /// <summary>
    /// Occurs when the list of events changes: events were added, updated or removed by the events of the feed,
    /// cleared by a new subscription or dropped by the <see cref="SizeLimit"/>.
    /// The handlers are removed by <see cref="Dispose()"/>; a handler added after it is ignored.
    /// </summary>
    public event EventHandler<EventModelChangedEventArgs<TE>>? EventsChanged
    {
        add
        {
            lock (_syncRoot)
            {
                if (!_disposed)
                {
                    _eventsChanged += value;
                }
            }
        }

        remove
        {
            lock (_syncRoot)
            {
                _eventsChanged -= value;
            }
        }
    }

    /// <summary>
    /// Gets the number of events in this model. It is not greater than <see cref="SizeLimit"/>.
    /// </summary>
    public int Count
    {
        get
        {
            lock (_syncRoot)
            {
                return CountImpl();
            }
        }
    }

    /// <summary>
    /// Gets or sets the size limit of this model; <see cref="int.MaxValue"/> (no limit) by default.
    /// When the limit is exceeded, the first events of the list are dropped.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">If the value is negative.</exception>
    public int SizeLimit
    {
        get
        {
            lock (_syncRoot)
            {
                return _sizeLimit;
            }
        }

        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The size limit must not be negative.");
            }

            lock (_syncRoot)
            {
                _sizeLimit = value;
                if (EnforceSizeLimit())
                {
                    NotifyChanged();
                }
            }

            DeliverChanges();
        }
    }

    /// <summary>
    /// Gets a value indicating whether this model is disposed.
    /// </summary>
    public bool IsDisposed
    {
        get
        {
            lock (_syncRoot)
            {
                return _disposed;
            }
        }
    }

    /// <summary>
    /// Gets the lock of this model.
    /// </summary>
    private protected object SyncRoot =>
        _syncRoot;

    /// <summary>
    /// Attaches this model to the feed. Attaching a disposed model does nothing.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    public void Attach(DXFeed feed)
    {
        if (feed == null)
        {
            throw new ArgumentNullException(nameof(feed));
        }

        lock (_syncRoot)
        {
            if (!_disposed)
            {
                _subscription.Attach(feed);
            }
        }
    }

    /// <summary>
    /// Detaches this model from the feed. The model keeps its symbol and its events.
    /// Detaching from a feed that this model is not attached to does nothing.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    public void Detach(DXFeed feed)
    {
        if (feed == null)
        {
            throw new ArgumentNullException(nameof(feed));
        }

        lock (_syncRoot)
        {
            if (!_disposed)
            {
                _subscription.Detach(feed);
            }
        }
    }

    /// <summary>
    /// Returns a copy of the list of events, ordered by the source id and then by the index.
    /// </summary>
    /// <returns>The events of this model.</returns>
    public List<TE> GetEvents()
    {
        lock (_syncRoot)
        {
            return GetEventsImpl();
        }
    }

    /// <summary>
    /// Clears the subscription of this model and, subsequently, all its events.
    /// </summary>
    public abstract void Clear();

    /// <summary>
    /// Disposes this model and makes it permanently detached from all feeds: it receives no more events and calls
    /// no more handlers. The list keeps its last events; a new symbol, source or from-time does not change it.
    /// Disposing a disposed model does nothing. Called on another thread while an <see cref="EventsChanged"/> handler
    /// runs, it waits for the handler to return. Called by a handler, it does not wait for the deliveries of events in
    /// progress on other threads; they end without changing the model.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Applies a batch of events of the subscription, as the feed does, and calls the handlers of the change.
    /// Internal for the tests and the benchmarks, which feed the model without a feed.
    /// </summary>
    /// <param name="events">The events of one batch.</param>
    internal void ProcessEvents(IEnumerable<IEventType> events)
    {
        lock (_syncRoot)
        {
            if (_disposed || _expectedEventSymbol == null)
            {
                return; // closed or not subscribed anymore: ignore buffered left-overs
            }

            var changed = false;
            SourceState? source = null;
            foreach (var eventType in events)
            {
                if (eventType is not TE e || !string.Equals(_expectedEventSymbol, e.EventSymbol, StringComparison.Ordinal))
                {
                    continue;
                }

                var sourceId = e.EventSource.Id;
                if (_expectedSourceId != null && _expectedSourceId != sourceId)
                {
                    continue; // left over from a previous source
                }

                if (source == null || source.Id != sourceId)
                {
                    source = GetOrAddSource(sourceId);
                }

                changed |= source.ProcessSnapshotAndTx(e);
            }

            changed |= EnforceSizeLimit();
            if (changed)
            {
                NotifyChanged();
            }
        }

        DeliverChanges();
    }

    /// <summary>
    /// Disposes this model.
    /// </summary>
    /// <param name="disposing"><c>true</c> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _eventsChanged = null;
            _changed = false;

            // A handler in progress on another thread ends before this method returns; no call starts after it.
            while (_deliveringThread != null && _deliveringThread != Thread.CurrentThread)
            {
                Monitor.Wait(_syncRoot);
            }
        }

        // No handler runs under the lock, so this thread does not hold it, and the deliveries in progress on other
        // threads, which closing the subscription waits for, see that the model is disposed and end.
        _subscription.Dispose();
    }

    /// <summary>
    /// Changes the subscription of this model; must be called under the <see cref="SyncRoot"/> lock, and followed by
    /// <see cref="DeliverChanges"/> after the lock is released.
    /// When the subscription changes, the list is cleared and the handlers are notified.
    /// A disposed model keeps its list and has no subscription to change.
    /// </summary>
    /// <param name="subscriptionSymbol">The subscription symbol, or <c>null</c> to unsubscribe.</param>
    /// <param name="eventSymbol">The symbol of the events to accept; ignored when not subscribed.</param>
    private protected void UpdateSubscription(object? subscriptionSymbol, object? eventSymbol)
    {
        if (_disposed || IsSameSubscription(_subscriptionSymbol, subscriptionSymbol))
        {
            return;
        }

        var changed = false;
        foreach (var source in _sources.Values)
        {
            changed |= source.Entries.Count > 0;
        }

        // Drop the pending snapshot and transaction state of the old symbol too.
        _sources.Clear();
        _subscriptionSymbol = subscriptionSymbol;
        _expectedEventSymbol = subscriptionSymbol == null ? null : eventSymbol?.ToString();
        _expectedSourceId = (subscriptionSymbol as IndexedEventSubscriptionSymbol<object>)?.Source.Id;
        if (subscriptionSymbol == null)
        {
            _subscription.Clear();
        }
        else
        {
            _subscription.SetSymbols(subscriptionSymbol);
        }

        if (changed)
        {
            NotifyChanged();
        }
    }

    /// <summary>
    /// Calls the <see cref="EventsChanged"/> handlers for the changes made so far, unless another thread is calling
    /// them: that thread reports these changes when its handlers return. Must be called after a change, with the
    /// <see cref="SyncRoot"/> lock released, as the handlers are called outside it. If a handler throws, the changes
    /// made meanwhile on other threads are still reported, and then the first exception is rethrown.
    /// </summary>
    private protected void DeliverChanges()
    {
        lock (_syncRoot)
        {
            if (!_changed || _deliveringThread != null)
            {
                return;
            }

            _deliveringThread = Thread.CurrentThread;
        }

        ExceptionDispatchInfo? failure = null;
        var delivering = true;
        try
        {
            while (delivering)
            {
                EventHandler<EventModelChangedEventArgs<TE>>? handlers;
                List<TE> events;
                lock (_syncRoot)
                {
                    handlers = _eventsChanged;
                    if (!_changed || handlers == null)
                    {
                        // Leave the delivery under the lock of the last check: a later change sees no delivering
                        // thread and is delivered by the thread that made it.
                        _changed = false;
                        _deliveringThread = null;
                        delivering = false;
                        Monitor.PulseAll(_syncRoot);
                        break;
                    }

                    _changed = false;
                    events = GetEventsImpl();
                }

                try
                {
                    handlers(this, new EventModelChangedEventArgs<TE>(events));
                }
                catch (Exception e)
                {
                    failure ??= ExceptionDispatchInfo.Capture(e);
                }
            }
        }
        finally
        {
            if (delivering)
            {
                lock (_syncRoot)
                {
                    _deliveringThread = null;
                    Monitor.PulseAll(_syncRoot);
                }
            }
        }

        failure?.Throw();
    }

    private static bool IsSameSubscription(object? oldSymbol, object? newSymbol)
    {
        if (!Equals(oldSymbol, newSymbol))
        {
            return false;
        }

        // The equality of time series subscription symbols ignores the from-time, but a new from-time is a new
        // subscription.
        return oldSymbol is not TimeSeriesSubscriptionSymbol<object> oldTimeSeries ||
               newSymbol is not TimeSeriesSubscriptionSymbol<object> newTimeSeries ||
               oldTimeSeries.FromTime == newTimeSeries.FromTime;
    }

    private static bool IsSnapshotEnd(TE e) =>
        (e.EventFlags & (EventFlags.SnapshotEnd | EventFlags.SnapshotSnip)) != 0;

    private SourceState GetOrAddSource(int sourceId)
    {
        if (!_sources.TryGetValue(sourceId, out var source))
        {
            source = new SourceState(sourceId);
            _sources.Add(sourceId, source);
        }

        return source;
    }

    private int CountImpl()
    {
        var count = 0;
        foreach (var source in _sources.Values)
        {
            count += source.Entries.Count;
        }

        return count;
    }

    private List<TE> GetEventsImpl()
    {
        var events = new List<TE>(CountImpl());
        foreach (var source in _sources.Values)
        {
            events.AddRange(source.Entries.Values);
        }

        return events;
    }

    private bool EnforceSizeLimit()
    {
        var excess = CountImpl() - _sizeLimit;
        if (excess <= 0)
        {
            return false;
        }

        foreach (var source in _sources.Values)
        {
            while (excess > 0 && source.Entries.Count > 0)
            {
                source.Entries.RemoveAt(0);
                excess--;
            }

            if (excess == 0)
            {
                break;
            }
        }

        return true;
    }

    // Marks the list as changed under the lock; DeliverChanges calls the handlers after the lock is released.
    private void NotifyChanged() =>
        _changed = true;

    private sealed class SourceState
    {
        // Events deferred while a snapshot is in progress or a transaction is pending.
        private readonly List<TE> _pendingEvents = new();
        private bool _snapshotPart;
        private bool _snapshotFull;

        public SourceState(int id) =>
            Id = id;

        public int Id { get; }

        public SortedList<long, TE> Entries { get; } = new();

        // Returns true when the entries changed.
        public bool ProcessSnapshotAndTx(TE e)
        {
            var eventFlags = e.EventFlags;
            var tx = (eventFlags & EventFlags.TxPending) != 0;
            if ((eventFlags & EventFlags.SnapshotBegin) != 0)
            {
                _snapshotPart = true;
                _snapshotFull = false;
                _pendingEvents.Clear(); // remove any unprocessed leftovers on a new snapshot
            }

            // Process the snapshot end only after the snapshot begin was received.
            if (_snapshotPart && IsSnapshotEnd(e))
            {
                _snapshotPart = false;
                _snapshotFull = true;
            }

            if (tx || _snapshotPart)
            {
                _pendingEvents.Add(e); // defer while a snapshot is in progress or a transaction is pending
                return false;
            }

            var changed = false;
            if (_snapshotFull)
            {
                // A complete snapshot replaces all previous events of this source.
                changed = Entries.Count > 0;
                Entries.Clear();
                _snapshotFull = false;
            }

            foreach (var pending in _pendingEvents)
            {
                changed |= ProcessEvent(pending);
            }

            if (_pendingEvents.Count > 0)
            {
                _pendingEvents.Clear();
                if (_pendingEvents.Capacity > 1024)
                {
                    _pendingEvents.Capacity = 0; // do not hold the memory of a large snapshot
                }
            }

            changed |= ProcessEvent(e);
            return changed;
        }

        private bool ProcessEvent(TE e)
        {
            if ((e.EventFlags & EventFlags.RemoveEvent) != 0)
            {
                return Entries.Remove(e.Index); // a removal of a missing event changes nothing
            }

            e.EventFlags = 0; // the stored events have no flags
            Entries[e.Index] = e;
            return true;
        }
    }
}
