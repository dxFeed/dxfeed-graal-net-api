// <copyright file="OnDemandPropertyValueNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Native.OnDemand;

/// <summary>
/// The old or the new value of an on-demand service property (<c>dxfg_v4_on_demand_property_value_t</c>).
/// <see cref="Kind"/> tells which field holds the value; the other fields are 0.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OnDemandPropertyValueNative
{
    /// <summary>The value is null.</summary>
    public const int KindNull = 0;

    /// <summary>A boolean in <see cref="BooleanValue"/>: 0 or 1.</summary>
    public const int KindBoolean = 1;

    /// <summary>A double in <see cref="DoubleValue"/>.</summary>
    public const int KindDouble = 2;

    /// <summary>A time in <see cref="TimeValue"/>, in milliseconds since the Unix epoch.</summary>
    public const int KindTime = 3;

    /// <summary>A value of another type; no other field is set.</summary>
    public const int KindOther = 4;

    public int Kind;
    public int BooleanValue;
    public double DoubleValue;
    public long TimeValue;
}
