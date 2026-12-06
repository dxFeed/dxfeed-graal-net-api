// <copyright file="NuamOrderType.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Events.Custom.NuamOrderType;

namespace DxFeed.Graal.Net.Events.Custom;

/// <summary>
/// Type of orders on the Nuam Market.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/custom/NuamOrderType.html">Javadoc</a>.
/// </summary>
public enum NuamOrderType
{
    /// <summary>
    /// The order type is undefined, unknown or inapplicable.
    /// </summary>
    Undefined = 0,

    /// <summary>
    /// The order must execute within a limit price.
    /// </summary>
    Limit = 1,

    /// <summary>
    /// The order can execute at any price.
    /// </summary>
    Market = 2,

    /// <summary>
    /// The order is first executed as a market order. If it cannot be fully executed,
    /// any remaining quantity is then converted into a limit order, with the execution price serving as the limit.
    /// </summary>
    MarketToLimit = 3,

    /// <summary>
    /// The order is entered without a price and if there is a best price on the same side of the order book (BBO),
    /// the order will be given this price and added to the order book.
    /// </summary>
    BestOrder = 4,

    /// <summary>
    /// Imbalance orders only participate in auctions and only if there is a surplus on the same side
    /// as the imbalance order. Imbalance orders are not part of the EP calculation.
    /// </summary>
    Imbalance = 5,
}

/// <summary>
/// Class extension for <see cref="NuamOrderType"/> enum.
/// </summary>
internal static class NuamOrderTypeExt
{
    // The order type takes 4 bits of the Nuam flags, so every 4-bit value has an entry, as in Java.
    private static readonly NuamOrderType[] Values = EnumUtil.CreateEnumArrayByValue(Undefined, 16);

    /// <summary>
    /// Returns an enum constant of the <see cref="NuamOrderType"/> by integer code bit pattern.
    /// </summary>
    /// <param name="value">The specified value.</param>
    /// <returns>The enum constant of the specified enum type with the specified value.</returns>
    public static NuamOrderType ValueOf(int value) =>
        Values[value];
}
