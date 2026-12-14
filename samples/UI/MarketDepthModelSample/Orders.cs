// <copyright file="Orders.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using DxFeed.Graal.Net.Events.Market;

namespace MarketDepthModelSample;

/// <summary>
/// The Orders class is responsible for managing and updating collections of buy and sell orders.
/// It provides the rows of the buy and sell tables and methods to update them.
/// </summary>
public class Orders
{
    private readonly RangedObservableCollection<OrderRow> buyOrders = new();
    private readonly RangedObservableCollection<OrderRow> sellOrders = new();

    /// <summary>
    /// Gets the rows of the buy orders.
    /// </summary>
    public IEnumerable<OrderRow> BuyOrders => buyOrders;

    /// <summary>
    /// Gets the rows of the sell orders.
    /// </summary>
    public IEnumerable<OrderRow> SellOrders => sellOrders;

    /// <summary>
    /// Updates the buy orders collection with a new set of orders.
    /// </summary>
    /// <param name="orders">The new set of buy orders.</param>
    public void UpdateBuy(IEnumerable<Order> orders) =>
        buyOrders.ReplaceRange(ToRows(orders));

    /// <summary>
    /// Updates the sell orders collection with a new set of orders.
    /// </summary>
    /// <param name="orders">The new set of sell orders.</param>
    public void UpdateSell(IEnumerable<Order> orders) =>
        sellOrders.ReplaceRange(ToRows(orders));

    /// <summary>
    /// Removes all buy and sell orders.
    /// </summary>
    public void Clear()
    {
        buyOrders.Clear();
        sellOrders.Clear();
    }

    /// <summary>
    /// Copies the orders into numbered rows of the table.
    /// </summary>
    /// <param name="orders">The orders of one side of the book, in their order.</param>
    /// <returns>The rows, numbered from 1.</returns>
    private static IEnumerable<OrderRow> ToRows(IEnumerable<Order> orders) =>
        orders.Select((order, i) => new OrderRow(i + 1, order));
}
