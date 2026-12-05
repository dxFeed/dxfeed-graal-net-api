// <copyright file="ImbalanceSide.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Events.Market.ImbalanceSide;

namespace DxFeed.Graal.Net.Events.Market;

/// <summary>
/// The side of an <see cref="OrderImbalance"/>.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/market/ImbalanceSide.html">Javadoc</a>.
/// </summary>
public enum ImbalanceSide
{
    /// <summary>
    /// Side is undefined, unknown or inapplicable.
    /// </summary>
    Undefined,

    /// <summary>
    /// Buy side (bid) imbalance.
    /// </summary>
    Buy,

    /// <summary>
    /// Sell side (ask or offer) imbalance.
    /// </summary>
    Sell,

    /// <summary>
    /// No order imbalance exists.
    /// </summary>
    NoImbalance,

    /// <summary>
    /// Insufficient orders to calculate imbalance.
    /// Applicable only to NASDAQ and OTC Markets exchanges.
    /// </summary>
    InsufficientOrders,

    /// <summary>
    /// Imbalance calculation is paused.
    /// Applicable only to NASDAQ exchange.
    /// </summary>
    Paused,
}

/// <summary>
/// Class extension for <see cref="ImbalanceSide"/> enum.
/// </summary>
internal static class ImbalanceSideExt
{
    private static readonly ImbalanceSide[] Values = EnumUtil.CreateEnumBitMaskArrayByValue(Undefined);

    /// <summary>
    /// Returns an enum constant of the <see cref="ImbalanceSide"/> by integer code bit pattern.
    /// </summary>
    /// <param name="value">The specified value.</param>
    /// <returns>The enum constant of the specified enum type with the specified value.</returns>
    public static ImbalanceSide ValueOf(int value) =>
        Values[value];
}
