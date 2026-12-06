// <copyright file="NuamTimeInForceType.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Events.Custom.NuamTimeInForceType;

namespace DxFeed.Graal.Net.Events.Custom;

/// <summary>
/// Type of Time in Force for the orders on the Nuam Market.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/custom/NuamTimeInForceType.html">Javadoc</a>.
/// </summary>
public enum NuamTimeInForceType
{
    /// <summary>
    /// The time in force type is undefined, unknown or inapplicable.
    /// </summary>
    Undefined = 0,

    /// <summary>
    /// The order will expire at the end of the day it was entered.
    /// </summary>
    RestOfDay = 1,

    /// <summary>
    /// Good-Til-Cancelled: the order will rest on the order book until it is cancelled or fully executed.
    /// </summary>
    Gtc = 2,

    /// <summary>
    /// In continuous matching the order will execute upon reception but never added to the order book.
    /// In an auction period it will be added to the order book in order to participate in the next uncross.
    /// </summary>
    ImmediateOrCancel = 3,

    /// <summary>
    /// In continuous matching the order will execute upon reception but never added to the order book.
    /// The difference compared to <see cref="ImmediateOrCancel"/> is this order must execute in full.
    /// </summary>
    FillOrKill = 4,

    /// <summary>
    /// The order will expire at the end of the specified session.
    /// This time in force type uses <see cref="NuamOrder.TimeInForceData"/> for the session id.
    /// </summary>
    GoodTilSession = 5,

    /// <summary>
    /// The order will expire after the defined number of days where the day the order is entered is counted as one day.
    /// This time in force type uses <see cref="NuamOrder.TimeInForceData"/> for the number of days.
    /// </summary>
    NumberOfDays = 6,
}

/// <summary>
/// Class extension for <see cref="NuamTimeInForceType"/> enum.
/// </summary>
internal static class NuamTimeInForceTypeExt
{
    // The time in force type takes 4 bits of the Nuam flags, so every 4-bit value has an entry, as in Java.
    private static readonly NuamTimeInForceType[] Values = EnumUtil.CreateEnumArrayByValue(Undefined, 16);

    /// <summary>
    /// Returns an enum constant of the <see cref="NuamTimeInForceType"/> by integer code bit pattern.
    /// </summary>
    /// <param name="value">The specified value.</param>
    /// <returns>The enum constant of the specified enum type with the specified value.</returns>
    public static NuamTimeInForceType ValueOf(int value) =>
        Values[value];
}
