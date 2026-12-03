// <copyright file="DXPublisher.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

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
    /// Initializes a new instance of the <see cref="DXPublisher"/> class with specified publisher native.
    /// </summary>
    /// <param name="publisher">The specified publisher native.</param>
    internal DXPublisher(DXPublisherHandle publisher) =>
        this.publisher = publisher;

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
    /// Publishes events through the deprecated native entry point <c>dxfg_DXPublisher_publishEvents</c>.
    /// For the tools that compare it with the current one.
    /// </summary>
    /// <param name="events">The events to publish.</param>
    internal void PublishEventsLegacy(params IEventType[] events) =>
        publisher.PublishEventsLegacy(events);
}
