// <copyright file="DXFeedTimeSeriesSubscription.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Subscription;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Extends <see cref="DXFeedSubscription"/> to conveniently subscribe to time series of events for a set of symbols
/// and event types (<see cref="ITimeSeriesEvent"/>), as the Java <c>DXFeedTimeSeriesSubscription</c> does.
/// Create it with <see cref="DXFeed.CreateTimeSeriesSubscription(Type[])"/>.
/// <br/>
/// The subscription receives the events whose time is at or after <see cref="FromTime"/>. Its symbols are subscribed
/// as <see cref="TimeSeriesSubscriptionSymbol"/> with the current from-time: <see cref="DXFeedSubscription.SymbolsAdded"/>
/// reports them so, while <see cref="DXFeedSubscription.GetSymbols"/> returns them as they were added.
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXFeedTimeSeriesSubscription.html">Javadoc</a>.
/// </summary>
public sealed class DXFeedTimeSeriesSubscription : DXFeedSubscription
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DXFeedTimeSeriesSubscription"/> class.
    /// </summary>
    /// <param name="subscriptionNative">The native time series subscription.</param>
    /// <param name="eventTypeSet">The event types.</param>
    internal DXFeedTimeSeriesSubscription(SubscriptionNative subscriptionNative, ISet<Type> eventTypeSet)
        : base(subscriptionNative, eventTypeSet)
    {
    }

    /// <summary>
    /// Gets or sets the earliest time of the events that the subscription receives, in milliseconds since the Unix
    /// epoch (1970-01-01T00:00:00Z). It is <see cref="long.MaxValue"/> for a new subscription, which receives no events
    /// until the time is set.
    /// </summary>
    /// <remarks>
    /// Setting a new time subscribes all symbols again with it, as the Java API does by setting the same symbols:
    /// <see cref="DXFeedSubscription.SymbolsAdded"/> reports them with the new time. Setting the current time does
    /// nothing. The time can be read and set on a closed subscription too.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public long FromTime
    {
        get => GetFromTime();
        set => SetFromTime(value);
    }

    /// <summary>
    /// Returns the earliest time of the events that the subscription receives; see <see cref="FromTime"/>.
    /// </summary>
    /// <returns>The time in milliseconds since the Unix epoch.</returns>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public long GetFromTime() =>
        UseNative(native => native.GetFromTime());

    /// <summary>
    /// Sets the earliest time of the events that the subscription receives; see <see cref="FromTime"/>.
    /// </summary>
    /// <param name="fromTime">The time in milliseconds since the Unix epoch.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void SetFromTime(long fromTime) =>
        UseNative(native => native.SetFromTime(fromTime));

    /// <summary>
    /// Sets the earliest time of the events that the subscription receives; see <see cref="FromTime"/>.
    /// The time is truncated to milliseconds.
    /// </summary>
    /// <param name="fromTime">The time.</param>
    /// <exception cref="ObjectDisposedException">If the subscription is disposed.</exception>
    public void SetFromTime(DateTimeOffset fromTime) =>
        SetFromTime(fromTime.ToUnixTimeMilliseconds());
}
