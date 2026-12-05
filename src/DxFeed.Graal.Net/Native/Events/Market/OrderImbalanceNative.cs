// <copyright file="OrderImbalanceNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Native.Events.Market;

/// <summary>
/// The structure contains all the fields required
/// to build an <see cref="OrderImbalance"/> (<c>dxfg_order_imbalance_t</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct OrderImbalanceNative(
    EventTypeNative EventType,
    int SourceId,
    long TimeSequence,
    double RefPrice,
    double PairedSize,
    double ImbalanceSize,
    double NearPrice,
    double FarPrice,
    int Flags);
