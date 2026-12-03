// <copyright file="NetTestUnits.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The time units and the rate shared by the lines, the statistics and the summary, so that they agree.
/// </summary>
internal static class NetTestUnits
{
    /// <summary>
    /// The nanoseconds of a millisecond.
    /// </summary>
    public const long NanosPerMilli = 1_000_000;

    /// <summary>
    /// The nanoseconds of a second.
    /// </summary>
    public const long NanosPerSecond = 1_000_000_000;

    /// <summary>
    /// The records per second of a time span, <c>records * 1e9 / nanos</c> with integer division; 0 for an empty
    /// span.
    /// </summary>
    /// <param name="records">The records.</param>
    /// <param name="nanos">The length of the span in nanoseconds.</param>
    /// <returns>The rate, clamped to <see cref="long"/>.</returns>
    public static long RatePerSecond(Int128 records, long nanos) =>
        records <= 0 || nanos <= 0 ? 0 : Clamp(records * NanosPerSecond / nanos);

    /// <summary>
    /// Clamps a value to the range of <see cref="long"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The clamped value.</returns>
    public static long Clamp(Int128 value) =>
        value > long.MaxValue ? long.MaxValue : value < long.MinValue ? long.MinValue : (long)value;
}
