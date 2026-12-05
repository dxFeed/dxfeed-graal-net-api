// <copyright file="AuctionType.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Events.Market.AuctionType;

namespace DxFeed.Graal.Net.Events.Market;

/// <summary>
/// The type of an auction of an <see cref="OrderImbalance"/>.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/market/AuctionType.html">Javadoc</a>.
/// </summary>
public enum AuctionType
{
    /// <summary>
    /// Type is undefined, unknown or inapplicable.
    /// </summary>
    Undefined,

    /// <summary>
    /// Represents an opening auction.
    /// </summary>
    Opening,

    /// <summary>
    /// Represents a closing auction.
    /// </summary>
    Closing,

    /// <summary>
    /// Represents a reopening auction, after a halt or pause and IPO.
    /// </summary>
    Reopening,

    /// <summary>
    /// Other auction types.
    /// </summary>
    Other,
}

/// <summary>
/// Class extension for <see cref="AuctionType"/> enum.
/// </summary>
internal static class AuctionTypeExt
{
    private static readonly AuctionType[] Values = EnumUtil.CreateEnumBitMaskArrayByValue(Undefined);

    /// <summary>
    /// Returns an enum constant of the <see cref="AuctionType"/> by integer code bit pattern.
    /// </summary>
    /// <param name="value">The specified value.</param>
    /// <returns>The enum constant of the specified enum type with the specified value.</returns>
    public static AuctionType ValueOf(int value) =>
        Values[value];
}
