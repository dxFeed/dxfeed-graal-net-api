// <copyright file="OrderRow.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Utils;

namespace MarketDepthModelSample;

/// <summary>
/// A row of the order table: a copy of the fields of an <see cref="Order"/> that the table shows,
/// with its number in the side of the book.
/// </summary>
public sealed class OrderRow
{
    private static readonly TimeFormat TimeFormat = TimeFormat.Default.WithMillis();

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderRow"/> class.
    /// </summary>
    /// <param name="number">The number of the order in its side of the book, starting from 1.</param>
    /// <param name="order">The order.</param>
    public OrderRow(int number, Order order)
    {
        Number = number;
        Symbol = order.EventSymbol;
        DateTime = TimeFormat.Format(order.Time);
        Exchange = StringUtil.EncodeChar(order.ExchangeCode);
        Source = order.EventSource;
        Scope = order.Scope;
        MarketMaker = order.MarketMaker;
        Price = order.Price;
        Size = order.Size;
    }

    /// <summary>Gets the number of the order in its side of the book, starting from 1.</summary>
    public int Number { get; }

    /// <summary>Gets the symbol of the order.</summary>
    public string? Symbol { get; }

    /// <summary>Gets the time of the order.</summary>
    public string DateTime { get; }

    /// <summary>Gets the exchange code.</summary>
    public string Exchange { get; }

    /// <summary>Gets the source of the order.</summary>
    public OrderSource Source { get; }

    /// <summary>Gets the scope of the order.</summary>
    public Scope Scope { get; }

    /// <summary>Gets the market maker.</summary>
    public string? MarketMaker { get; }

    /// <summary>Gets the price.</summary>
    public double Price { get; }

    /// <summary>Gets the size.</summary>
    public double Size { get; }
}
