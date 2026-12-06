// <copyright file="DXFeed.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Feed;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Main entry class for dxFeed API.
/// This class is a wrapper for <see cref="FeedNative"/>.
/// <br/>
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXFeed.html"><b>Read it first Javadoc.</b></a>
/// </summary>
public class DXFeed
{
    /// <summary>
    /// Feed native wrapper.
    /// </summary>
    private readonly FeedNative _feedNative;

    /// <summary>
    /// The subscriptions attached to this feed, which the feed keeps alive as the Java feed does. A subscription
    /// leaves the set when it is detached or closed (<see cref="DXFeedSubscription.Close"/>), and all leave it when
    /// the endpoint closes. Guarded by <see cref="_attachedLock"/>; compared by reference, since a class derived from
    /// <see cref="DXFeedSubscription"/> may override <see cref="object.Equals(object)"/>.
    /// </summary>
    private readonly HashSet<DXFeedSubscription> _attachedSubscription = new(ReferenceComparer.Instance);

    /// <summary>
    /// The lock of <see cref="_attachedSubscription"/> and <see cref="_closed"/>. It is taken under the state lock of a
    /// subscription, never the other way round.
    /// </summary>
    private readonly object _attachedLock = new();

    /// <summary>
    /// Whether the endpoint of this feed is closed: the feed holds no subscription any more.
    /// </summary>
    private bool _closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DXFeed"/> class with specified feed native.
    /// </summary>
    /// <param name="feedNative">The specified feed native.</param>
    internal DXFeed(FeedNative feedNative) =>
        _feedNative = feedNative;

    /// <summary>
    /// Gets a default application-wide singleton instance of feed.
    /// Most applications use only a single data-source and should rely on this method to get one.
    /// </summary>
    /// <returns>The <see cref="DXFeed"/>.</returns>
    public static DXFeed GetInstance() =>
        DXEndpoint.GetInstance().GetFeed();

    /// <summary>
    /// Creates new subscription for a list of event types that is <i>attached</i> to this feed.
    /// </summary>
    /// <param name="eventTypes">
    /// The list of event types.
    /// Events types must be implement <see cref="IEventType"/> and have <see cref="EventCodeAttribute"/>.
    /// </param>
    /// <returns>The created <see cref="DXFeedSubscription"/>.</returns>
    /// <exception cref="ArgumentException">
    /// If one on the specified <see cref="Type"/> has no <see cref="EventCodeAttribute"/>.
    /// </exception>
    public DXFeedSubscription CreateSubscription(params Type[] eventTypes)
    {
        var eventCodes = EventCodeAttribute.GetEventCodes(eventTypes);
        DXFeedSubscription sub = new(_feedNative.CreateSubscription(eventCodes), new HashSet<Type>(eventTypes));
        sub.RecordAttachment(this);
        return sub;
    }

    /// <summary>
    /// Creates new subscription for a list of event types that is <i>attached</i> to this feed.
    /// </summary>
    /// <param name="eventTypes">
    /// The list of event types.
    /// Events types must be implement <see cref="IEventType"/> and have <see cref="EventCodeAttribute"/>.
    /// </param>
    /// <returns>The created subscription.</returns>
    /// <exception cref="ArgumentException">
    /// If one on the specified <see cref="Type"/> has no <see cref="EventCodeAttribute"/>.
    /// </exception>
    public DXFeedSubscription CreateSubscription(IEnumerable<Type> eventTypes) =>
        CreateSubscription(eventTypes.ToArray());

    /// <summary>
    /// Creates a new time series subscription for the event types that is <i>attached</i> to this feed, as the Java
    /// <c>DXFeed.createTimeSeriesSubscription</c> does. Its <see cref="DXFeedTimeSeriesSubscription.FromTime"/> is
    /// <see cref="long.MaxValue"/>: it receives no events until the time is set.
    /// </summary>
    /// <param name="eventTypes">
    /// The event types; each must implement <see cref="ITimeSeriesEvent"/> and have <see cref="EventCodeAttribute"/>.
    /// </param>
    /// <returns>The created subscription.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="eventTypes"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="eventTypes"/> is empty or holds <c>null</c> or a type that is not a time series event type.
    /// </exception>
    public DXFeedTimeSeriesSubscription CreateTimeSeriesSubscription(params Type[] eventTypes) =>
        CreateTimeSeriesSubscription((IEnumerable<Type>)eventTypes);

    /// <summary>
    /// Creates a new time series subscription for the event types that is <i>attached</i> to this feed; see
    /// <see cref="CreateTimeSeriesSubscription(Type[])"/>.
    /// </summary>
    /// <param name="eventTypes">
    /// The event types; each must implement <see cref="ITimeSeriesEvent"/> and have <see cref="EventCodeAttribute"/>.
    /// </param>
    /// <returns>The created subscription.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="eventTypes"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="eventTypes"/> is empty or holds <c>null</c> or a type that is not a time series event type.
    /// </exception>
    public DXFeedTimeSeriesSubscription CreateTimeSeriesSubscription(IEnumerable<Type> eventTypes)
    {
        var eventTypeSet = DXFeedSubscription.ToEventTypeSet(eventTypes, nameof(eventTypes));
        foreach (var eventType in eventTypeSet)
        {
            if (!typeof(ITimeSeriesEvent).IsAssignableFrom(eventType))
            {
                throw new ArgumentException($"{eventType} is not a time series event type.", nameof(eventTypes));
            }
        }

        var eventCodes = EventCodeAttribute.GetEventCodes(eventTypeSet.ToArray()).ToList();
        var native = eventCodes.Count == 1
            ? _feedNative.CreateTimeSeriesSubscription(eventCodes[0])
            : _feedNative.CreateTimeSeriesSubscription(eventCodes);
        DXFeedTimeSeriesSubscription sub = new(native, eventTypeSet);
        sub.RecordAttachment(this);
        return sub;
    }

    /// <summary>
    /// Returns the last event for the specified event instance.
    /// This method works only for event types that implement <see cref="ILastingEvent"/> marker interface.
    /// This method <b>does not</b> make any remote calls to the uplink data provider.
    /// It just retrieves last received event from the local cache of this feed.
    /// The events are stored in the cache only if there is some
    /// attached <see cref="DXFeedSubscription"/> that is subscribed to the corresponding symbol and event type.
    /// <see cref="WildcardSymbol.All"/> subscription does not count for that purpose.
    ///
    /// <p>Use <see cref="GetLastEventAsync{T}"/> method
    /// if an event needs to be requested in the absence of subscription.</p>
    ///
    /// <p>This method fills in the values for the last event into the <c>event</c> argument.
    /// If the last event is not available for any reason (no subscription, no connection to uplink, etc).
    /// then the event object is not changed.
    /// This method always returns the same <c>event</c> instance that is passed to it as an argument.</p>
    ///
    /// <p>This method provides no way to distinguish a case when there is no subscription from the case when
    /// there is a subscription, but the event data have not arrived yet. It is recommended to use
    /// <see cref="GetLastEventIfSubscribed{TE}"/> method
    /// instead of this <c>GetLastEvent</c> method to fail-fast in case when the subscription was supposed to be
    /// set by the logic of the code, since <see cref="GetLastEventIfSubscribed{TE}"/>
    /// method returns null when there is no subscription.</p>
    ///
    /// <p>Note, that this method does not work when <see cref="DXEndpoint"/> was created with
    /// <see cref="DXEndpoint.Role.StreamFeed"/> role (never fills in the event).</p>
    ///
    /// </summary>
    /// <param name="e">The event.</param>
    /// <typeparam name="TE">The type of event.</typeparam>
    /// <returns>The same event.</returns>
    public TE GetLastEvent<TE>(TE e)
        where TE : ILastingEvent =>
        _feedNative.GetLastEvent(e);

    /// <summary>
    /// Returns the last events for the specified list of event instances.
    /// This is a bulk version of <see cref="GetLastEvent{TE}"/> method.
    ///
    /// <p>Note, that this method does not work when <see cref="DXEndpoint"/> was created with
    /// <see cref="DXEndpoint.Role.StreamFeed"/> role (never fills in the event).</p>
    ///
    /// </summary>
    /// <param name="events">The collection of events.</param>
    /// <typeparam name="TE">The type of event.</typeparam>
    /// <returns>The same collection of events.</returns>
    public IList<TE> GetLastEvents<TE>(IList<TE> events)
        where TE : ILastingEvent =>
        _feedNative.GetLastEvents(events);

    /// <summary>
    /// Returns the last event for the specified event type and symbol if there is a subscription for it.
    /// This method works only for event types that implement <see cref="ILastingEvent"/> marker interface.
    /// This method <b>does not</b> make any remote calls to the uplink data provider.
    /// It just retrieves last received event from the local cache of this feed.
    /// The events are stored in the cache only if there is some
    /// attached <see cref="DXFeedSubscription"/> that is subscribed to the corresponding event type and symbol.
    /// The subscription can also be permanently defined using <see cref="DXEndpoint"/> properties.
    /// <see cref="WildcardSymbol.All"/> subscription does not count for that purpose.
    /// If there is no subscription, then this method returns null.
    ///
    /// <p>If there is a subscription, but the event has not arrived from the uplink data provider,
    /// this method returns a non-initialized event object: its <see cref="IEventType.EventSymbol"/>
    /// property is set to the requested symbol, but all the other properties have their default values.</p>
    ///
    /// <p>Use <see cref="GetLastEventAsync{T}"/> method
    /// if an event needs to be requested in the absence of subscription.</p>
    ///
    /// <p>Note, that this method does not work when <see cref="DXEndpoint"/> was created with
    /// <see cref="DXEndpoint.Role.StreamFeed"/> role (never fills in the event).</p>
    ///
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <typeparam name="TE">The event type.</typeparam>
    /// <returns>The event or null if there is no subscription for the specified event type and symbol.</returns>
    public TE? GetLastEventIfSubscribed<TE>(object symbol)
        where TE : ILastingEvent =>
        _feedNative.GetLastEventIfSubscribed<TE>(symbol);

    /// <summary>
    /// Returns the last event for the specified event type and symbol if there is a subscription for it.
    /// This is the former, misspelled name of <see cref="GetLastEventIfSubscribed{TE}"/>; it behaves the same way.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <typeparam name="TE">The event type.</typeparam>
    /// <returns>The event or null if there is no subscription for the specified event type and symbol.</returns>
    [Obsolete("Use GetLastEventIfSubscribed instead. This method will be removed in the next major version.")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TE? GetLasEventIfSubscribed<TE>(object symbol)
        where TE : ILastingEvent =>
        GetLastEventIfSubscribed<TE>(symbol);

    /// <summary>
    /// Returns the indexed events for the specified event type, symbol and source
    /// if there is a subscription for them.
    /// This method works only for event types that implement <see cref="IIndexedEvent"/> interface.
    /// This method <b>does not</b> make any remote calls to the uplink data provider.
    /// It just retrieves the last received events from the local cache of this feed.
    /// The events are stored in the cache only if there is some
    /// attached <see cref="DXFeedSubscription"/> that is subscribed to the corresponding event type, symbol and source
    /// (an <see cref="IndexedEventSubscriptionSymbol{T}"/> with this symbol and source, or the symbol itself for the
    /// default source). The subscription can also be permanently defined using <see cref="DXEndpoint"/> properties.
    /// <see cref="WildcardSymbol.All"/> subscription does not count for that purpose.
    ///
    /// <p>The events are ordered by <see cref="IIndexedEvent.Index"/>, and their
    /// <see cref="IIndexedEvent.EventFlags"/> are always zero. The list is not a consistent snapshot:
    /// use <see cref="GetIndexedEventsAsync{TE}"/> to request one.</p>
    ///
    /// <p>If there is no subscription, or there is a subscription but the events have not arrived yet,
    /// this method returns an empty list: the two cases cannot be told apart by the result.</p>
    ///
    /// <p>Note, that this method does not work when <see cref="DXEndpoint"/> was created with
    /// <see cref="DXEndpoint.Role.StreamFeed"/> role (always returns an empty list).</p>
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <param name="source">The source of the events, for example <see cref="OrderSource.NTV"/>.</param>
    /// <typeparam name="TE">The event type.</typeparam>
    /// <returns>A new list of the events; empty if there is no subscription or no data.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="source"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <typeparamref name="TE"/> has no <see cref="EventCodeAttribute"/>.
    /// </exception>
    /// <exception cref="JavaException">
    /// If the request fails, for example when <paramref name="symbol"/> is <c>null</c>.
    /// </exception>
    public IList<TE> GetIndexedEventsIfSubscribed<TE>(object symbol, IndexedEventSource source)
        where TE : IIndexedEvent
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        return _feedNative.GetIndexedEventsIfSubscribed<TE>(symbol, source);
    }

    /// <summary>
    /// Returns the time series events for the specified event type, symbol and a range of time
    /// if there is a subscription for them.
    /// This method works only for event types that implement <see cref="ITimeSeriesEvent"/> interface.
    /// This method <b>does not</b> make any remote calls to the uplink data provider.
    /// It just retrieves the last received events from the local cache of this feed.
    /// The events are stored in the cache only if there is some
    /// attached <see cref="DXFeedSubscription"/> that is subscribed to the corresponding event type and symbol
    /// (with a <see cref="TimeSeriesSubscriptionSymbol{T}"/>) from a time that is not later than
    /// <paramref name="fromTime"/>. The subscription can also be permanently defined using
    /// <see cref="DXEndpoint"/> properties.
    /// <see cref="WildcardSymbol.All"/> subscription does not count for that purpose.
    ///
    /// <p>The events are ordered by <see cref="ITimeSeriesEvent.Time"/>, and their
    /// <see cref="IIndexedEvent.EventFlags"/> are always zero. The list is not a consistent snapshot:
    /// use <see cref="GetTimeSeriesAsync{T}"/> to request one.</p>
    ///
    /// <p>If there is no subscription, or there is a subscription but the events have not arrived yet,
    /// this method returns an empty list: the two cases cannot be told apart by the result.</p>
    ///
    /// <p>Note, that this method does not work when <see cref="DXEndpoint"/> was created with
    /// <see cref="DXEndpoint.Role.StreamFeed"/> role (always returns an empty list).</p>
    /// </summary>
    /// <param name="symbol">The symbol, without the <see cref="TimeSeriesSubscriptionSymbol{T}"/> wrapper.</param>
    /// <param name="fromTime">
    /// The time, inclusive, to return events from, in milliseconds since Unix epoch
    /// (see <see cref="ITimeSeriesEvent.Time"/>).
    /// </param>
    /// <param name="toTime">
    /// The time, inclusive, to return events to, in milliseconds since Unix epoch.
    /// Use <see cref="long.MaxValue"/> to return events without an upper limit on time.
    /// </param>
    /// <typeparam name="TE">The event type.</typeparam>
    /// <returns>A new list of the events; empty if there is no subscription or no data.</returns>
    /// <exception cref="ArgumentException">
    /// If <typeparamref name="TE"/> has no <see cref="EventCodeAttribute"/>.
    /// </exception>
    /// <exception cref="JavaException">
    /// If the request fails, for example when <paramref name="symbol"/> is <c>null</c>.
    /// </exception>
    public IList<TE> GetTimeSeriesIfSubscribed<TE>(object symbol, long fromTime, long toTime)
        where TE : ITimeSeriesEvent =>
        _feedNative.GetTimeSeriesIfSubscribed<TE>(symbol, fromTime, toTime);

    /// <summary>
    /// Requests the last event for the specified event type and symbol.
    /// This method works only for event types that implement <see cref="ILastingEvent"/> marker interface.
    /// This method requests the data from the uplink data provider,
    /// creates new event of the specified event type,
    /// and completes the resulting task with this event.
    /// The request works also without a subscription, and its result is a snapshot:
    /// use a <see cref="DXFeedSubscription"/> for the updates in real time.
    ///
    /// <p>If the data is not available for a transient reason (no connection to the uplink, etc.),
    /// the task completes when the issue is resolved, which may take arbitrarily long:
    /// use the <paramref name="token"/> to limit the wait. If the data is permanently not available
    /// (not supported), the task fails with <see cref="JavaException"/>.</p>
    ///
    /// <p>The task is completed by a thread of the executor of the <see cref="DXEndpoint"/> of this feed.
    /// With an endpoint built with an <see cref="Native.Executors.InPlaceExecutor"/>
    /// (<see cref="DXEndpoint.Builder.WithExecutor"/>), the task completes only while that executor runs its tasks
    /// (<see cref="Native.Executors.InPlaceExecutor.ProcessAllPendingTasks"/>): an executor that is never run leaves
    /// the task pending. The close of the endpoint does not complete the task either (as in the C++ API).
    /// A cancellation of the <paramref name="token"/> ends it at once nonetheless.</p>
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <param name="token">
    /// The cancellation token. Its cancellation cancels the request and ends the task as cancelled at once.
    /// </param>
    /// <typeparam name="T">The type of event.</typeparam>
    /// <returns>
    /// The task for the result of the request. It fails with <see cref="OperationCanceledException"/> when the
    /// <paramref name="token"/> is cancelled (also when it is already cancelled; then no request is made), and with
    /// <see cref="JavaException"/> when the request fails.
    /// </returns>
    public async Task<T> GetLastEventAsync<T>(object symbol, CancellationToken token = default)
        where T : ILastingEvent
    {
        token.ThrowIfCancellationRequested();
        return await _feedNative.GetLastEventAsync<T>(symbol, token).ConfigureAwait(false);
    }

    /// <summary>
    /// Requests time series of events for the specified event type, symbol, and a range of time.
    /// This method works only for event types that implement <see cref="ITimeSeriesEvent"/> interface.
    /// This method requests the data from the uplink data provider,
    /// creates a list of events of the specified event type,
    /// and completes the resulting task with this list.
    /// The events are ordered by <see cref="ITimeSeriesEvent.Time"/>, and the task completes only when a consistent
    /// snapshot has been received. The range and the depth of the events are limited by the uplink data provider.
    /// The request works also without a subscription, and its result is a snapshot:
    /// use a <see cref="DXFeedSubscription"/> for the updates in real time.
    ///
    /// <p>If the data is not available for a transient reason (no connection to the uplink, etc.),
    /// the task completes when the issue is resolved, which may take arbitrarily long:
    /// use the <paramref name="token"/> to limit the wait. If the data is permanently not available
    /// (not supported), the task fails with <see cref="JavaException"/>.</p>
    ///
    /// <p>The task is completed by a thread of the executor of the <see cref="DXEndpoint"/> of this feed.
    /// With an endpoint built with an <see cref="Native.Executors.InPlaceExecutor"/>
    /// (<see cref="DXEndpoint.Builder.WithExecutor"/>), the task completes only while that executor runs its tasks
    /// (<see cref="Native.Executors.InPlaceExecutor.ProcessAllPendingTasks"/>): an executor that is never run leaves
    /// the task pending. A cancellation of the <paramref name="token"/> ends it at once nonetheless.
    /// The close of the endpoint cancels the request: the task fails with <see cref="JavaException"/>.</p>
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <param name="from">The time, inclusive, to request events from <see cref="ITimeSeriesEvent.Time"/>.</param>
    /// <param name="to">The time, inclusive, to request events to <see cref="ITimeSeriesEvent.Time"/>.
    /// Use long.MaxValue to retrieve events without an upper limit on time.</param>
    /// <param name="token">
    /// The cancellation token. Its cancellation cancels the request and ends the task as cancelled at once.
    /// </param>
    /// <typeparam name="T">The event type.</typeparam>
    /// <returns>
    /// The task for the result of the request. It fails with <see cref="OperationCanceledException"/> when the
    /// <paramref name="token"/> is cancelled (also when it is already cancelled; then no request is made), and with
    /// <see cref="JavaException"/> when the request fails.
    /// </returns>
    public async Task<IEnumerable<T>> GetTimeSeriesAsync<T>(
        object symbol,
        long from,
        long to,
        CancellationToken token = default)
        where T : ITimeSeriesEvent
    {
        token.ThrowIfCancellationRequested();
        return await _feedNative.GetTimeSeriesAsync<T>(symbol, from, to, token).ConfigureAwait(false);
    }

    /// <summary>
    /// Requests the last events for the specified event type and a collection of symbols.
    /// This method works only for event types that implement <see cref="ILastingEvent"/> marker interface.
    /// This method requests the data from the uplink data provider in one bulk request, which is much faster
    /// than a <see cref="GetLastEventAsync{T}"/> call per symbol, creates new events of the specified event type,
    /// and completes the resulting task with the list of these events, one per symbol, in the order of the symbols.
    /// The request works also without a subscription, and its result is a snapshot:
    /// use a <see cref="DXFeedSubscription"/> for the updates in real time.
    ///
    /// <p>The task succeeds, fails or is cancelled as a whole: it completes when the event of every symbol has
    /// been received, and the first failure fails the task and cancels the requests of the other symbols.
    /// If the data is not available for a transient reason (no connection to the uplink, etc.),
    /// the task completes when the issue is resolved, which may take arbitrarily long:
    /// use the <paramref name="token"/> to limit the wait. If the data is permanently not available
    /// (not supported), the task fails with <see cref="JavaException"/>.
    /// An empty collection of symbols gives an empty list at once, without a request.</p>
    ///
    /// <p>The task is completed by a thread of the executor of the <see cref="DXEndpoint"/> of this feed.
    /// With an endpoint built with an <see cref="Native.Executors.InPlaceExecutor"/>
    /// (<see cref="DXEndpoint.Builder.WithExecutor"/>), the task completes only while that executor runs its tasks
    /// (<see cref="Native.Executors.InPlaceExecutor.ProcessAllPendingTasks"/>): an executor that is never run leaves
    /// the task pending. The close of the endpoint does not complete the task either (as in the C++ API).
    /// A cancellation of the <paramref name="token"/> ends it at once nonetheless.</p>
    /// </summary>
    /// <param name="symbols">The collection of the symbols; a symbol may occur several times.</param>
    /// <param name="token">
    /// The cancellation token. Its cancellation cancels the requests and ends the task as cancelled at once.
    /// </param>
    /// <typeparam name="TE">The type of event.</typeparam>
    /// <returns>
    /// The task for a new list of the events, in the order of <paramref name="symbols"/>. It fails with
    /// <see cref="ArgumentNullException"/> when <paramref name="symbols"/> is <c>null</c>,
    /// with <see cref="OperationCanceledException"/> when the <paramref name="token"/> is cancelled (also when it is
    /// already cancelled; then no request is made), and with <see cref="JavaException"/> when a request fails.
    /// </returns>
    public async Task<IList<TE>> GetLastEventsAsync<TE>(
        IEnumerable<object> symbols,
        CancellationToken token = default)
        where TE : ILastingEvent
    {
        if (symbols == null)
        {
            throw new ArgumentNullException(nameof(symbols));
        }

        token.ThrowIfCancellationRequested();
        var symbolArray = symbols.ToArray();
        if (symbolArray.Length == 0)
        {
            return new List<TE>();
        }

        var events = await _feedNative.GetLastEventsAsync<TE>(symbolArray, token).ConfigureAwait(false);
        return new List<TE>(events);
    }

    /// <summary>
    /// Requests the indexed events for the specified event type, symbol and source.
    /// This method works only for event types that implement <see cref="IIndexedEvent"/> interface.
    /// This method requests the data from the uplink data provider,
    /// creates a list of events of the specified event type,
    /// and completes the resulting task with this list.
    /// The events are ordered by <see cref="IIndexedEvent.Index"/>, and the task completes only when a consistent
    /// snapshot has been received; the <see cref="IIndexedEvent.EventFlags"/> of the events are always zero,
    /// so the list must not be published again with a <see cref="DXPublisher"/>.
    /// The request works also without a subscription, and its result is a snapshot:
    /// use a <see cref="DXFeedSubscription"/> for the updates in real time.
    ///
    /// <p>Use <see cref="IndexedEventSource.DEFAULT"/> for the events that have no multiple sources
    /// (<see cref="Events.Options.Series"/>, for example) and an <see cref="OrderSource"/> for the events with multiple sources
    /// (<see cref="Order"/>, for example). The synthetic order sources are not supported.</p>
    ///
    /// <p>If the data is not available for a transient reason (no subscription, no connection to the uplink, etc.),
    /// the task completes when the issue is resolved, which may take arbitrarily long:
    /// use the <paramref name="token"/> to limit the wait. If the data is permanently not available
    /// (not supported), the task fails with <see cref="JavaException"/>.</p>
    ///
    /// <p>The task is completed by a thread of the executor of the <see cref="DXEndpoint"/> of this feed.
    /// With an endpoint built with an <see cref="Native.Executors.InPlaceExecutor"/>
    /// (<see cref="DXEndpoint.Builder.WithExecutor"/>), the task completes only while that executor runs its tasks
    /// (<see cref="Native.Executors.InPlaceExecutor.ProcessAllPendingTasks"/>): an executor that is never run leaves
    /// the task pending. The close of the endpoint does not necessarily complete the task.
    /// A cancellation of the <paramref name="token"/> ends it at once nonetheless.</p>
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <param name="source">The source of the events, for example <see cref="OrderSource.NTV"/>.</param>
    /// <param name="token">
    /// The cancellation token. Its cancellation cancels the request and ends the task as cancelled at once.
    /// </param>
    /// <typeparam name="TE">The event type.</typeparam>
    /// <returns>
    /// The task for the result of the request. It fails with <see cref="ArgumentNullException"/> when
    /// <paramref name="source"/> is <c>null</c>, with <see cref="OperationCanceledException"/> when the
    /// <paramref name="token"/> is cancelled (also when it is already cancelled; then no request is made), and with
    /// <see cref="JavaException"/> when the request fails.
    /// </returns>
    public async Task<IEnumerable<TE>> GetIndexedEventsAsync<TE>(
        object symbol,
        IndexedEventSource source,
        CancellationToken token = default)
        where TE : IIndexedEvent
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        token.ThrowIfCancellationRequested();
        return await _feedNative.GetIndexedEventsAsync<TE>(symbol, source, token).ConfigureAwait(false);
    }

    /// <summary>
    /// Attaches the subscription to this feed: from now on the feed delivers its events to the subscription, and
    /// keeps it alive until it is detached or closed or the endpoint of this feed closes. A subscription may be
    /// attached to several feeds.
    /// </summary>
    /// <remarks>
    /// Attaching a subscription that is already attached to this feed, or a closed one, does nothing; so does
    /// attaching to the feed of a closed endpoint. <see cref="DXFeedSubscription.Close"/> detaches the subscription
    /// from every feed. The method is thread-safe: concurrent calls of it, <see cref="DetachSubscription"/> and
    /// <see cref="DXFeedSubscription.Close"/> never leave the feed holding a subscription that is not attached, also
    /// when they are called from listeners and handlers of subscriptions.
    /// </remarks>
    /// <param name="subscription">
    /// The subscription, for example one created by the constructor of <see cref="DXFeedSubscription"/>.
    /// </param>
    /// <exception cref="ArgumentNullException">If <paramref name="subscription"/> is <c>null</c>.</exception>
    public void AttachSubscription(DXFeedSubscription subscription)
    {
        if (subscription == null)
        {
            throw new ArgumentNullException(nameof(subscription));
        }

        subscription.AttachTo(this);
    }

    /// <summary>
    /// Detaches the subscription from this feed: the feed no longer delivers its events to the subscription and no
    /// longer keeps it alive. The subscription keeps its symbols, listeners and the events it has received, and can be
    /// attached again.
    /// </summary>
    /// <remarks>
    /// Detaching a subscription that is not attached to this feed, or a closed one, does nothing.
    /// The method is thread-safe.
    /// </remarks>
    /// <param name="subscription">The subscription.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="subscription"/> is <c>null</c>.</exception>
    public void DetachSubscription(DXFeedSubscription subscription)
    {
        if (subscription == null)
        {
            throw new ArgumentNullException(nameof(subscription));
        }

        subscription.DetachFrom(this, false);
    }

    /// <summary>
    /// Detaches the subscription from this feed as <see cref="DetachSubscription"/> does, and also asks the feed to
    /// clear the data that it has delivered to the subscription. The subscription keeps its symbols and listeners and
    /// can be attached again.
    /// </summary>
    /// <remarks>
    /// The Java API documents the clearing as publishing empty events, which have only their symbol set; whether the
    /// listeners receive any depends on the endpoint and its data, and with a local hub endpoint they receive none,
    /// so do not rely on them. Despite its name, the method does not remove the symbols of the subscription.
    /// Detaching a subscription that is not attached to this feed, or a closed one, does nothing.
    /// The method is thread-safe.
    /// </remarks>
    /// <param name="subscription">The subscription.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="subscription"/> is <c>null</c>.</exception>
    public void DetachSubscriptionAndClear(DXFeedSubscription subscription)
    {
        if (subscription == null)
        {
            throw new ArgumentNullException(nameof(subscription));
        }

        subscription.DetachFrom(this, true);
    }

    /// <summary>
    /// Gets underlying "feed native wrapper".
    /// </summary>
    /// <returns>Returns the feed native associated with this feed.</returns>
    internal FeedNative GetNative() =>
        _feedNative;

    /// <summary>
    /// Releases the attached subscriptions when the endpoint closes; the feed holds none after it.
    /// </summary>
    internal void Close()
    {
        List<DXFeedSubscription> released;
        lock (_attachedLock)
        {
            _closed = true;
            released = new List<DXFeedSubscription>(_attachedSubscription);
            _attachedSubscription.Clear();
        }

        foreach (var subscription in released)
        {
            subscription.RemoveFeed(this);
        }
    }

    /// <summary>
    /// Returns whether this feed holds the subscription in its set of attached subscriptions.
    /// </summary>
    /// <param name="subscription">The subscription.</param>
    /// <returns><c>true</c> if the feed holds it.</returns>
    internal bool HoldsSubscription(DXFeedSubscription subscription)
    {
        lock (_attachedLock)
        {
            return _attachedSubscription.Contains(subscription);
        }
    }

    /// <summary>
    /// Adds the subscription to the set of attached subscriptions, unless the endpoint of this feed is closed.
    /// </summary>
    /// <param name="subscription">The subscription.</param>
    /// <returns><c>false</c> if the endpoint is closed: the feed does not hold the subscription.</returns>
    internal bool TryHoldSubscription(DXFeedSubscription subscription)
    {
        lock (_attachedLock)
        {
            if (_closed)
            {
                return false;
            }

            _attachedSubscription.Add(subscription);
            return true;
        }
    }

    /// <summary>
    /// Removes a detached or closed subscription from the set of attached subscriptions.
    /// </summary>
    /// <param name="subscription">The subscription.</param>
    internal void RemoveAttachedSubscription(DXFeedSubscription subscription)
    {
        lock (_attachedLock)
        {
            _attachedSubscription.Remove(subscription);
        }
    }

    /// <summary>
    /// Compares subscriptions by reference.
    /// </summary>
    private sealed class ReferenceComparer : IEqualityComparer<DXFeedSubscription>
    {
        public static readonly ReferenceComparer Instance = new();

        public bool Equals(DXFeedSubscription? x, DXFeedSubscription? y) =>
            ReferenceEquals(x, y);

        public int GetHashCode(DXFeedSubscription obj) =>
            RuntimeHelpers.GetHashCode(obj);
    }
}
