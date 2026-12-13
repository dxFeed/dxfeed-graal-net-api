// <copyright file="PriceLevelRow.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;

namespace PriceLevelBookSample;

/// <summary>
/// A row of the price level table: a copy of the fields of a <see cref="PriceLevel"/> that the table shows,
/// with its number in the side of the book.
/// </summary>
public sealed class PriceLevelRow
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PriceLevelRow"/> class.
    /// </summary>
    /// <param name="number">The number of the price level in its side of the book, starting from 1.</param>
    /// <param name="priceLevel">The price level.</param>
    public PriceLevelRow(int number, PriceLevel priceLevel)
    {
        Number = number;
        Symbol = priceLevel.EventSymbol;
        Source = priceLevel.EventSource;
        Price = priceLevel.Price;
        Size = priceLevel.Size;
    }

    /// <summary>Gets the number of the price level in its side of the book, starting from 1.</summary>
    public int Number { get; }

    /// <summary>Gets the symbol of the price level.</summary>
    public string? Symbol { get; }

    /// <summary>Gets the source of the price level.</summary>
    public IndexedEventSource Source { get; }

    /// <summary>Gets the price.</summary>
    public double Price { get; }

    /// <summary>Gets the size.</summary>
    public double Size { get; }
}
