// <copyright file="DXPublisher.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Publisher;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Provides API for publishing of events to local or remote <see cref="DXFeed"/>.
/// This class is a wrapper for <see cref="DXPublisherHandle"/>.
/// <br/>
/// For more details see <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXPublisher.html">Javadoc</a>.
/// </summary>
public class DXPublisher
{
    /// <summary>
    /// Publisher native wrapper.
    /// </summary>
    private readonly DXPublisherHandle publisher;

    /// <summary>
    /// Lock for <see cref="_subscriptions"/> and <see cref="_closed"/>.
    /// </summary>
    private readonly object _subscriptionsLock = new();

    /// <summary>
    /// The subscriptions returned by <see cref="GetSubscription"/>, one per event type.
    /// </summary>
    private readonly Dictionary<Type, DXPublisherSubscription> _subscriptions = new();

    /// <summary>
    /// Checks whether the endpoint of this publisher is closed.
    /// </summary>
    private readonly Func<bool> _isEndpointClosed;

    /// <summary>
    /// Whether <see cref="Close"/> was called.
    /// </summary>
    private bool _closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DXPublisher"/> class with specified publisher native.
    /// </summary>
    /// <param name="publisher">The specified publisher native.</param>
    /// <param name="isEndpointClosed">Checks whether the endpoint of the publisher is closed.</param>
    internal DXPublisher(DXPublisherHandle publisher, Func<bool> isEndpointClosed)
    {
        this.publisher = publisher;
        _isEndpointClosed = isEndpointClosed;
    }

    /// <summary>
    /// Gets a default application-wide singleton instance of <see cref="DXPublisher"/>.
    /// </summary>
    /// <returns>The <see cref="DXPublisher"/>.</returns>
    public static DXPublisher GetInstance() =>
        DXEndpoint.GetInstance(DXEndpoint.Role.Publisher).GetPublisher();

    /// <summary>
    /// Publishes events to the corresponding feed. If the <see cref="DXEndpoint"/> of this publisher has
    /// <see cref="DXEndpoint.Role.Publisher"/> role and it is connected, the
    /// published events will be delivered to the remote endpoints. Local <see cref="DXEndpoint.GetFeed"/> will
    /// always receive published events.
    /// <para>
    /// If the <see cref="DXEndpoint"/> of this publisher is closed, the events are dropped silently: the call does not
    /// throw.
    /// </para>
    /// </summary>
    /// <param name="events">The list of events to publish.</param>
    public void PublishEvents(params IEventType[] events) =>
        publisher.PublishEvents(events);

    /// <summary>
    /// Publishes events to the corresponding feed. If the <see cref="DXEndpoint"/> of this publisher has
    /// <see cref="DXEndpoint.Role.Publisher"/> role and it is connected, the
    /// published events will be delivered to the remote endpoints. Local <see cref="DXEndpoint.GetFeed"/> will
    /// always receive published events.
    /// <para>
    /// If the <see cref="DXEndpoint"/> of this publisher is closed, the events are dropped silently: the call does not
    /// throw.
    /// </para>
    /// </summary>
    /// <param name="events">The collection of events to publish.</param>
    public void PublishEvents(IEnumerable<IEventType> events) =>
        PublishEvents(events.ToArray());

    /// <summary>
    /// Gets the observable set of the symbols that the feeds subscribe to for the event type: a data provider uses it
    /// to publish events only for the symbols its clients want.
    /// <br/>
    /// The same publisher returns the same subscription for the same event type. It is closed when the endpoint of
    /// this publisher is closed; on a closed endpoint this method returns a closed subscription.
    /// <br/>
    /// For more details see
    /// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXPublisher.html#getSubscription-java.lang.Class-">Javadoc</a>.
    /// </summary>
    /// <example>
    /// Publishes a profile for each subscribed symbol:
    /// <code>
    /// var publisher = endpoint.GetPublisher();
    /// publisher.GetSubscription(typeof(Profile)).SymbolsAdded += (_, e) =&gt;
    ///     publisher.PublishEvents(e.Symbols.OfType&lt;string&gt;().Select(s =&gt; new Profile(s) { Description = "Test symbol" }));
    /// </code>
    /// </example>
    /// <param name="eventType">The event type.</param>
    /// <returns>The subscription of this publisher for the event type.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="eventType"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If <paramref name="eventType"/> is not a supported event type.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public DXPublisherSubscription GetSubscription(Type eventType)
    {
        if (eventType == null)
        {
            throw new ArgumentNullException(nameof(eventType));
        }

        var eventCode = EventCodeAttribute.GetEventCode(eventType);
        lock (_subscriptionsLock)
        {
            if (!_subscriptions.TryGetValue(eventType, out var subscription))
            {
                // The endpoint is checked too: a publisher created while its endpoint was closing may never be
                // closed by the endpoint.
                subscription = new DXPublisherSubscription(
                    eventType,
                    _closed || _isEndpointClosed() ? null : publisher.GetSubscription(eventCode));
                _subscriptions.Add(eventType, subscription);
            }

            return subscription;
        }
    }

    /// <summary>
    /// Closes the subscriptions of this publisher after the native close of its endpoint, and makes
    /// <see cref="GetSubscription"/> return closed ones. Later calls close only the subscriptions added since.
    /// </summary>
    internal void Close()
    {
        List<DXPublisherSubscription> subscriptions;
        lock (_subscriptionsLock)
        {
            _closed = true;
            subscriptions = new List<DXPublisherSubscription>(_subscriptions.Values);
        }

        foreach (var subscription in subscriptions)
        {
            try
            {
                subscription.Close();
            }
            catch (Exception e)
            {
                // ToDo Add log entry.
                Console.Error.WriteLine($"Exception when a publisher subscription is closed: {e}");
            }
        }
    }

    /// <summary>
    /// Publishes events through the deprecated native entry point <c>dxfg_DXPublisher_publishEvents</c>.
    /// For the tools that compare it with the current one.
    /// </summary>
    /// <param name="events">The events to publish.</param>
    internal void PublishEventsLegacy(params IEventType[] events) =>
        publisher.PublishEventsLegacy(events);
}
