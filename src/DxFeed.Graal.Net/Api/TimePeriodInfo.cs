// <copyright file="TimePeriodInfo.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The bounds of an aggregation period that was applied: the result of
/// <see cref="DXFeedSubscription.GetAggregationPeriodInfo"/> and <see cref="DXEndpoint.GetAggregationPeriodInfo"/>.
/// A bound is <c>null</c> while it is unknown, for example before the first events arrive.
/// </summary>
public readonly struct TimePeriodInfo : IEquatable<TimePeriodInfo>
{
    /// <summary>
    /// The info with both bounds unknown.
    /// </summary>
    public static readonly TimePeriodInfo Unknown;

    /// <summary>
    /// Initializes a new instance of the <see cref="TimePeriodInfo"/> struct.
    /// </summary>
    /// <param name="min">The minimum period, or <c>null</c> if unknown.</param>
    /// <param name="max">The maximum period, or <c>null</c> if unknown.</param>
    public TimePeriodInfo(TimeSpan? min, TimeSpan? max)
    {
        Min = min;
        Max = max;
    }

    /// <summary>
    /// Gets the minimum period, or <c>null</c> if it is unknown.
    /// </summary>
    public TimeSpan? Min { get; }

    /// <summary>
    /// Gets the maximum period, or <c>null</c> if it is unknown.
    /// </summary>
    public TimeSpan? Max { get; }

    /// <summary>
    /// Gets a value indicating whether both bounds are unknown.
    /// </summary>
    public bool IsUnknown =>
        Min == null && Max == null;

    /// <summary>
    /// Determines whether the two infos are equal.
    /// </summary>
    /// <param name="left">The first info.</param>
    /// <param name="right">The second info.</param>
    /// <returns><c>true</c> if the bounds are equal.</returns>
    public static bool operator ==(TimePeriodInfo left, TimePeriodInfo right) =>
        left.Equals(right);

    /// <summary>
    /// Determines whether the two infos differ.
    /// </summary>
    /// <param name="left">The first info.</param>
    /// <param name="right">The second info.</param>
    /// <returns><c>true</c> if a bound differs.</returns>
    public static bool operator !=(TimePeriodInfo left, TimePeriodInfo right) =>
        !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(TimePeriodInfo other) =>
        Min == other.Min && Max == other.Max;

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is TimePeriodInfo other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        (Min.GetHashCode() * 397) ^ Max.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() =>
        IsUnknown ? "TimePeriodInfo{unknown}" : $"TimePeriodInfo{{min={Format(Min)}, max={Format(Max)}}}";

    /// <summary>
    /// Creates the info from the bounds in milliseconds of the native library, negative if unknown.
    /// </summary>
    /// <param name="minMillis">The minimum period in milliseconds.</param>
    /// <param name="maxMillis">The maximum period in milliseconds.</param>
    /// <returns>The info.</returns>
    internal static TimePeriodInfo FromMillis(long minMillis, long maxMillis) =>
        new(ToTimeSpan(minMillis), ToTimeSpan(maxMillis));

    private static TimeSpan? ToTimeSpan(long millis)
    {
        if (millis < 0)
        {
            return null;
        }

        return millis > TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond
            ? TimeSpan.MaxValue
            : TimeSpan.FromTicks(millis * TimeSpan.TicksPerMillisecond);
    }

    private static string Format(TimeSpan? period) =>
        period?.ToString() ?? "unknown";
}
