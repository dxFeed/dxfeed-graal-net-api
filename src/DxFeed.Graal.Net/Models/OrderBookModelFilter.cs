// <copyright file="OrderBookModelFilter.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// Chooses the orders that an <see cref="OrderBookModel"/> shows by their <see cref="Scope"/>.
/// The names and values are those of the Java <c>com.dxfeed.model.market.OrderBookModelFilter</c>.
/// <p>
/// When a filter accepts several scopes, the orders of a more detailed scope hide those of a less detailed one:
/// the individual orders hide the aggregate orders of their exchange and market maker, which hide the regional
/// order of their exchange, and any of them hides the composite order.
/// </p>
/// </summary>
public enum OrderBookModelFilter
{
    /// <summary>
    /// Only the composite orders (<see cref="Scope.Composite"/>): the best bid and offer of the market.
    /// </summary>
    Composite,

    /// <summary>
    /// Only the regional orders (<see cref="Scope.Regional"/>): the best bid and offer of each exchange.
    /// </summary>
    Regional,

    /// <summary>
    /// Only the aggregate orders (<see cref="Scope.Aggregate"/>): price levels or the best orders of market makers.
    /// </summary>
    Aggregate,

    /// <summary>
    /// Only the individual orders (<see cref="Scope.Order"/>).
    /// </summary>
    Order,

    /// <summary>
    /// The composite and the regional orders.
    /// </summary>
    CompositeRegional,

    /// <summary>
    /// The composite, the regional and the aggregate orders: all but the individual ones.
    /// </summary>
    CompositeRegionalAggregate,

    /// <summary>
    /// The orders of all scopes; the default filter of a new model.
    /// </summary>
    All,
}
