// <copyright file="NuamTimeAndSale.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;

namespace DxFeed.Graal.Net.Events.Custom;

/// <summary>
/// Represents an extension of <see cref="TimeAndSale"/> for the symbols traded on the Nuam Exchange.
/// It is the new Regional Holding that integrates the Santiago, Lima, and Colombia Stock Exchanges into a single market.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/custom/NuamTimeAndSale.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.NuamTimeAndSale)]
public class NuamTimeAndSale : TimeAndSale
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NuamTimeAndSale"/> class.
    /// </summary>
    public NuamTimeAndSale()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NuamTimeAndSale"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public NuamTimeAndSale(string? eventSymbol)
        : base(eventSymbol)
    {
    }

    /// <summary>
    /// Gets or sets the match ID, which uniquely identifies the match between the buyer
    /// and the seller associated with this transaction.
    /// This information is available only to participants of the deal and broker.
    /// </summary>
    public long MatchId { get; set; }

    /// <summary>
    /// Returns string representation of this Nuam time and sale event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "NuamTimeAndSale{" + BaseFieldsToString() +
        ", matchId=" + MatchId.ToString(CultureInfo.InvariantCulture) +
        "}";
}
