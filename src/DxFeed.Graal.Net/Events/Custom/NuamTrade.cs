// <copyright file="NuamTrade.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Events.Custom;

/// <summary>
/// Represents an extension of <see cref="Trade"/> for the symbols traded on the Nuam Exchange.
/// It is the new Regional Holding that integrates the Santiago, Lima, and Colombia Stock Exchanges into a single market.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/custom/NuamTrade.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.NuamTrade)]
public class NuamTrade : Trade
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NuamTrade"/> class.
    /// </summary>
    public NuamTrade()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NuamTrade"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public NuamTrade(string? eventSymbol)
        : base(eventSymbol)
    {
    }

    /// <summary>
    /// Gets or sets the time when the trade statistics information was updated. It can be used to distinguish
    /// between the last trade and the trade statistics updates.
    /// Time is measured in milliseconds between the current time and midnight, January 1, 1970 UTC.
    /// </summary>
    public long TradeStatTime { get; set; }

    /// <summary>
    /// Gets or sets the price of the last trade reported as significant by the exchange.
    /// For example, a trade cannot be considered significant if its price is below 1000 USD.
    /// </summary>
    public double LastSignificantPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the price of the last trade (for all deals) reported by the exchange.
    /// Unlike <see cref="LastSignificantPrice"/>, it represents the last trade price without any conditions.
    /// </summary>
    public double LastPriceForAll { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the number of trades reported by the exchange.
    /// </summary>
    public int NumberOfTrades { get; set; }

    /// <summary>
    /// Gets or sets the volume-weighted average price (VWAP) reported by the exchange.
    /// </summary>
    public double VWAP { get; set; } = double.NaN;

    /// <summary>
    /// Returns string representation of this Nuam trade event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "NuamTrade{" + BaseFieldsToString() +
        ", tradeStatTime=" + TimeFormat.Default.WithMillis().Format(TradeStatTime) +
        ", lastSignificantPrice=" + LastSignificantPrice.ToString(CultureInfo.InvariantCulture) +
        ", lastPriceForAll=" + LastPriceForAll.ToString(CultureInfo.InvariantCulture) +
        ", numberOfTrades=" + NumberOfTrades.ToString(CultureInfo.InvariantCulture) +
        ", vwap=" + VWAP.ToString(CultureInfo.InvariantCulture) +
        "}";
}
