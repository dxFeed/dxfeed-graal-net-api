// <copyright file="IndexedEventModel.cs" company="Devexperts LLC">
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
/// A model of a list of indexed events for one symbol, the managed port of the Java
/// <c>com.dxfeed.model.IndexedEventModel</c>. It keeps the events ordered by the source id and then by the index and
/// applies snapshots, transactions and removals as described in <see cref="AbstractIndexedEventModel{TE}"/>.
///
/// <para>The model subscribes to its <see cref="Symbol"/>, from all sources, or, when <see cref="Source"/> is set,
/// to the <see cref="IndexedEventSubscriptionSymbol"/> of the symbol and the source. A new symbol or source clears the
/// list.</para>
///
/// <example>
/// <code>
/// using var model = new IndexedEventModel&lt;Order&gt;(feed) { Symbol = "AAPL", Source = OrderSource.NTV };
/// model.EventsChanged += (_, args) => Console.WriteLine($"{args.Events.Count} orders");
/// </code>
/// </example>
/// </summary>
/// <typeparam name="TE">The type of the indexed events.</typeparam>
public sealed class IndexedEventModel<TE> : AbstractIndexedEventModel<TE>
    where TE : class, IIndexedEvent
{
    private object? _symbol;
    private IndexedEventSource? _source;

    /// <summary>
    /// Initializes a new instance of the <see cref="IndexedEventModel{TE}"/> class, not attached to any feed and
    /// not subscribed to any symbol.
    /// </summary>
    public IndexedEventModel()
        : base(null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="IndexedEventModel{TE}"/> class attached to the feed and
    /// not subscribed to any symbol.
    /// </summary>
    /// <param name="feed">The feed to attach to.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    public IndexedEventModel(DXFeed feed)
        : base(feed ?? throw new ArgumentNullException(nameof(feed)))
    {
    }

    /// <summary>
    /// Gets or sets the symbol of the events of this model, or <c>null</c> when not subscribed (the default).
    /// The events are matched by the string of the symbol, so pass the event symbol itself here and the source in
    /// <see cref="Source"/>, not an <see cref="IndexedEventSubscriptionSymbol"/>.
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
    /// Gets or sets the source of the events of this model, or <c>null</c> for all sources (the default).
    /// </summary>
    public IndexedEventSource? Source
    {
        get
        {
            lock (SyncRoot)
            {
                return _source;
            }
        }

        set
        {
            lock (SyncRoot)
            {
                _source = value;
                Update();
            }

            DeliverChanges();
        }
    }

    /// <summary>
    /// Clears the symbol and, subsequently, all events of this model. The source stays.
    /// </summary>
    public override void Clear() =>
        Symbol = null;

    private void Update()
    {
        object? subscriptionSymbol = null;
        if (_symbol != null)
        {
            subscriptionSymbol = _source == null ? _symbol : new IndexedEventSubscriptionSymbol(_symbol, _source);
        }

        UpdateSubscription(subscriptionSymbol, _symbol);
    }
}
