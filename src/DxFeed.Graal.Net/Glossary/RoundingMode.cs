// <copyright file="RoundingMode.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Glossary;

/// <summary>
/// Specifies a rounding behavior for price rounding. The values and their order are those of
/// <c>java.math.RoundingMode</c>.
/// </summary>
public enum RoundingMode
{
    /// <summary>
    /// Rounds away from zero: always increments the magnitude of the price.
    /// </summary>
    Up = 0,

    /// <summary>
    /// Rounds towards zero: never increments the magnitude of the price (truncates).
    /// </summary>
    Down = 1,

    /// <summary>
    /// Rounds towards positive infinity.
    /// </summary>
    Ceiling = 2,

    /// <summary>
    /// Rounds towards negative infinity.
    /// </summary>
    Floor = 3,

    /// <summary>
    /// Rounds to the nearest neighbor; if both neighbors are equidistant, rounds away from zero.
    /// </summary>
    HalfUp = 4,

    /// <summary>
    /// Rounds to the nearest neighbor; if both neighbors are equidistant, rounds towards zero.
    /// </summary>
    HalfDown = 5,

    /// <summary>
    /// Rounds to the nearest neighbor; if both neighbors are equidistant, rounds to the even neighbor.
    /// </summary>
    HalfEven = 6,

    /// <summary>
    /// Asserts that the price is already a multiple of the increment, so no rounding is necessary;
    /// otherwise the rounding method throws <see cref="System.ArithmeticException"/>.
    /// </summary>
    Unnecessary = 7,
}
