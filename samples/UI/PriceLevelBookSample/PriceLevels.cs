// <copyright file="PriceLevels.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Linq;

namespace PriceLevelBookSample;

/// <summary>
/// The PriceLevels class is responsible for managing and updating collections of buy and sell price levels.
/// It provides the rows of the buy and sell tables and methods to update them.
/// </summary>
public class PriceLevels
{
    private readonly RangedObservableCollection<PriceLevelRow> buyPriceLevels = new();
    private readonly RangedObservableCollection<PriceLevelRow> sellPriceLevels = new();

    /// <summary>
    /// Gets the rows of the buy price levels.
    /// </summary>
    public IEnumerable<PriceLevelRow> BuyPriceLevels => buyPriceLevels;

    /// <summary>
    /// Gets the rows of the sell price levels.
    /// </summary>
    public IEnumerable<PriceLevelRow> SellPriceLevels => sellPriceLevels;

    /// <summary>
    /// Updates the buy price levels collection with a new set of price levels.
    /// </summary>
    /// <param name="priceLevel">The new set of buy price levels.</param>
    public void UpdateBuy(IEnumerable<PriceLevel> priceLevel) =>
        buyPriceLevels.ReplaceRange(ToRows(priceLevel));

    /// <summary>
    /// Updates the sell price levels collection with a new set of price levels.
    /// </summary>
    /// <param name="priceLevel">The new set of sell price levels.</param>
    public void UpdateSell(IEnumerable<PriceLevel> priceLevel) =>
        sellPriceLevels.ReplaceRange(ToRows(priceLevel));

    /// <summary>
    /// Removes all buy and sell price levels.
    /// </summary>
    public void Clear()
    {
        buyPriceLevels.Clear();
        sellPriceLevels.Clear();
    }

    /// <summary>
    /// Copies the price levels into numbered rows of the table.
    /// </summary>
    /// <param name="priceLevels">The price levels of one side of the book, in their order.</param>
    /// <returns>The rows, numbered from 1.</returns>
    private static IEnumerable<PriceLevelRow> ToRows(IEnumerable<PriceLevel> priceLevels) =>
        priceLevels.Select((priceLevel, i) => new PriceLevelRow(i + 1, priceLevel));
}
