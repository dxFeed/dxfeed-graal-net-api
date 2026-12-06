// <copyright file="NuamTradeNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Native.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Custom;

/// <summary>
/// The structure contains all the fields required
/// to build a <see cref="NuamTrade"/>: <c>dxfg_nuam_trade_t</c> of the Graal Native SDK.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct NuamTradeNative(
    TradeNative Trade,
    long TradeStatTime,
    double LastSignificantPrice,
    double LastPriceForAll,
    int NumberOfTrades,
    double Vwap);
