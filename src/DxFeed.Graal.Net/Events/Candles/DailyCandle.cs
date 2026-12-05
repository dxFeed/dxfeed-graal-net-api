// <copyright file="DailyCandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Native.Events;

namespace DxFeed.Graal.Net.Events.Candles;

/// <summary>
/// In previous versions this class represented a candle with additional properties collected for optionable indices,
/// stocks, and futures on a daily basis, for example the implied volatility or the open interest.
/// All of them have moved to <see cref="Candle"/>, and this class has the same fields.
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/candle/DailyCandle.html">Javadoc</a>.
/// </summary>
[Obsolete("Use Candle instead.")]
[EventCode(EventCodeNative.DailyCandle)]
public class DailyCandle : Candle
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DailyCandle"/> class.
    /// </summary>
    public DailyCandle()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DailyCandle"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public DailyCandle(CandleSymbol eventSymbol)
        : base(eventSymbol)
    {
    }

    /// <summary>
    /// Returns string representation of this daily candle.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "DailyCandle{" + BaseFieldsToString() + "}";
}
