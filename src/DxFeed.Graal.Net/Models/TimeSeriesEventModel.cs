// <copyright file="TimeSeriesEventModel.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// A model of a list of time series events for one symbol from a time, the managed port of the Java
/// <c>com.dxfeed.model.TimeSeriesEventModel</c>. It keeps the events ordered by the index (that is, by the time)
/// and applies snapshots, transactions and removals as described in <see cref="AbstractIndexedEventModel{TE}"/>.
///
/// <para>The model subscribes to the <see cref="TimeSeriesSubscriptionSymbol"/> of its <see cref="Symbol"/> and
/// <see cref="FromTime"/> only when both are set; until then it receives nothing. A new symbol or from-time clears the
/// list and subscribes anew (unlike the Java model, which keeps the subscription of a new from-time).</para>
///
/// <example>
/// <code>
/// using var model = new TimeSeriesEventModel&lt;Candle&gt;(feed)
/// {
///     Symbol = "AAPL{=d}", FromTime = DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeMilliseconds(),
/// };
/// model.EventsChanged += (_, args) => Console.WriteLine($"{args.Events.Count} candles");
/// </code>
/// </example>
/// </summary>
/// <typeparam name="TE">The type of the time series events.</typeparam>
public sealed class TimeSeriesEventModel<TE> : AbstractIndexedEventModel<TE>
    where TE : class, ITimeSeriesEvent
{
    private object? _symbol;
    private long _fromTime = long.MaxValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeSeriesEventModel{TE}"/> class, not attached to any feed and
    /// not subscribed to any symbol.
    /// </summary>
    public TimeSeriesEventModel()
        : base(null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeSeriesEventModel{TE}"/> class attached to the feed and
    /// not subscribed to any symbol.
    /// </summary>
    /// <param name="feed">The feed to attach to.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    public TimeSeriesEventModel(DXFeed feed)
        : base(feed ?? throw new ArgumentNullException(nameof(feed)))
    {
    }

    /// <summary>
    /// Gets or sets the symbol of the events of this model, or <c>null</c> (the default).
    /// </summary>
    public object? Symbol
    {
        get
        {
            lock (SyncRoot)
            {
                return _symbol;
            }
        }

        set
        {
            lock (SyncRoot)
            {
                _symbol = value;
                Update();
            }

            DeliverChanges();
        }
    }

    /// <summary>
    /// Gets or sets the time, in milliseconds since the Unix epoch, from which this model subscribes to the events;
    /// <see cref="long.MaxValue"/> (not subscribed) by default.
    /// </summary>
    public long FromTime
    {
        get
        {
            lock (SyncRoot)
            {
                return _fromTime;
            }
        }

        set
        {
            lock (SyncRoot)
            {
                _fromTime = value;
                Update();
            }

            DeliverChanges();
        }
    }

    /// <summary>
    /// Clears the symbol and the from-time and, subsequently, all events of this model.
    /// </summary>
    public override void Clear()
    {
        lock (SyncRoot)
        {
            _symbol = null;
            _fromTime = long.MaxValue;
            Update();
        }

        DeliverChanges();
    }

    private void Update()
    {
        var subscriptionSymbol = _symbol == null || _fromTime == long.MaxValue
            ? null
            : new TimeSeriesSubscriptionSymbol(_symbol, _fromTime);
        UpdateSubscription(subscriptionSymbol, _symbol);
    }
}
