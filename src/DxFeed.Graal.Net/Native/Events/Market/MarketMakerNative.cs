// <copyright file="MarketMakerNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Market;

/// <summary>
/// The structure contains all the fields required
/// to build an <see cref="MarketMaker"/> (<c>dxfg_market_maker_t</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct MarketMakerNative(
    EventTypeNative EventType,
    int EventFlags,
    long Index,
    long BidTime,
    double BidPrice,
    double BidSize,
    long BidCount,
    long AskTime,
    double AskPrice,
    double AskSize,
    long AskCount);
