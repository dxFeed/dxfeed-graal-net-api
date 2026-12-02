// <copyright file="PriceIncrements.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net.Glossary;

/// <summary>
/// Represents a set of price increments (tick sizes) of an instrument: the minimal price step may depend on the
/// price range. The text form is the <see cref="Ipf.InstrumentProfile.PriceIncrements"/> string of an instrument
/// profile: <c>"INC [LIMIT; INC LIMIT; ...] INC"</c>, for example <c>"0.0001 1; 0.01"</c> means the increment 0.0001
/// for prices up to 1 and 0.01 above.
/// <para>
/// The instances are immutable and thread-safe. They wrap the Java objects of the dxFeed Graal Native SDK and need
/// no disposal. Equality, hash code and <see cref="ToString"/> are those of the Java object: two instances are equal
/// when their texts are equal.
/// </para>
/// <para>
/// Every <c>direction</c> parameter works as in Java: only its sign matters. A negative direction means
/// down (floor), a positive one means up (ceiling), zero means the nearest value where the method allows it.
/// Prices are handled symmetrically: a negative price is processed as the positive one with the direction negated.
/// </para>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/glossary/PriceIncrements.html">Javadoc</a>.
/// </summary>
public sealed class PriceIncrements : IEquatable<PriceIncrements>
{
    private static PriceIncrements? empty;

    private readonly GlossaryHandle handle;
    private string? text;
    private IReadOnlyList<double>? increments;
    private int hashCode;
    private volatile bool hasHashCode;

    private PriceIncrements(GlossaryHandle handle) =>
        this.handle = handle;

    /// <summary>
    /// Gets the empty price increments: <see cref="Text"/> is empty, <see cref="Increments"/> is <c>[0]</c>
    /// and every price increment is zero.
    /// </summary>
    public static PriceIncrements Empty =>
        empty ??= new PriceIncrements(PriceIncrementsNative.Empty());

    /// <summary>
    /// Gets the text form of these price increments, as it was parsed or as <see cref="FromIncrement"/> and
    /// <see cref="FromIncrements"/> formatted it.
    /// </summary>
    public string Text =>
        text ??= PriceIncrementsNative.GetText(handle);

    /// <summary>
    /// Gets the increments and the range limits as a read-only list of an odd length:
    /// <c>[inc0, limit0, inc1, limit1, ..., incN]</c>. Elements with even indices are increments,
    /// elements with odd indices are the upper limits of the ranges.
    /// </summary>
    public IReadOnlyList<double> Increments =>
        increments ??= Array.AsReadOnly(PriceIncrementsNative.GetPriceIncrements(handle));

    /// <summary>
    /// Returns whether two instances are equal.
    /// </summary>
    /// <param name="left">The first instance.</param>
    /// <param name="right">The second instance.</param>
    /// <returns><c>true</c> if both are <c>null</c> or their texts are equal.</returns>
    public static bool operator ==(PriceIncrements? left, PriceIncrements? right) =>
        left?.Equals(right) ?? right is null;

    /// <summary>
    /// Returns whether two instances are not equal.
    /// </summary>
    /// <param name="left">The first instance.</param>
    /// <param name="right">The second instance.</param>
    /// <returns><c>true</c> if the instances are not equal.</returns>
    public static bool operator !=(PriceIncrements? left, PriceIncrements? right) =>
        !(left == right);

    /// <summary>
    /// Returns an instance for the given text, in the format of <see cref="Ipf.InstrumentProfile.PriceIncrements"/>.
    /// </summary>
    /// <param name="text">The text, for example <c>"0.0001 1; 0.01"</c>; <c>null</c>, empty or a text of zeros
    /// gives <see cref="Empty"/>.</param>
    /// <returns>The price increments.</returns>
    /// <exception cref="ArgumentException">If the text is malformed or contains a NUL character, an increment or
    /// a limit is not a finite number of at least 1E-18, or the limits are not ascending; the Java exception, if any,
    /// is the inner exception.</exception>
    public static PriceIncrements Parse(string? text) =>
        new(PriceIncrementsNative.ValueOf(text));

    /// <summary>
    /// Returns an instance with a single increment for all prices.
    /// </summary>
    /// <param name="increment">The increment; zero gives <see cref="Empty"/>.</param>
    /// <returns>The price increments.</returns>
    /// <exception cref="ArgumentException">If the increment is negative, not finite or less than 1E-18;
    /// the Java exception is the inner exception.</exception>
    public static PriceIncrements FromIncrement(double increment) =>
        new(PriceIncrementsNative.ValueOf(increment));

    /// <summary>
    /// Returns an instance for the given increments and limits in the layout of <see cref="Increments"/>:
    /// <c>[inc0, limit0, inc1, limit1, ..., incN]</c>.
    /// </summary>
    /// <param name="increments">The increments and limits; <c>null</c>, empty or <c>[0]</c> gives
    /// <see cref="Empty"/>.</param>
    /// <returns>The price increments.</returns>
    /// <exception cref="ArgumentException">If the length is even, an increment or a limit is not a finite number
    /// of at least 1E-18, or the limits are not ascending; the Java exception is the inner exception.</exception>
    public static PriceIncrements FromIncrements(IEnumerable<double>? increments) =>
        new(PriceIncrementsNative.ValueOf(increments));

    /// <summary>
    /// Returns the increment of the first price range, the one for the lowest prices.
    /// </summary>
    /// <returns>The increment, or zero for <see cref="Empty"/>.</returns>
    public double GetPriceIncrement() =>
        PriceIncrementsNative.GetPriceIncrement(handle);

    /// <summary>
    /// Returns the increment for the given price. At a range limit the smaller increment of the two ranges
    /// is returned.
    /// </summary>
    /// <param name="price">The price; <c>NaN</c> gives the increment of the first range.</param>
    /// <returns>The increment.</returns>
    public double GetPriceIncrement(double price) =>
        PriceIncrementsNative.GetPriceIncrement(handle, price);

    /// <summary>
    /// Returns the increment for the given price and direction. The direction matters only at a range limit:
    /// a positive one gives the increment of the upper range, a negative one of the lower range, and zero
    /// the smaller of them.
    /// </summary>
    /// <param name="price">The price; <c>NaN</c> gives the increment of the first range.</param>
    /// <param name="direction">The direction, only its sign matters.</param>
    /// <returns>The increment.</returns>
    public double GetPriceIncrement(double price, int direction) =>
        PriceIncrementsNative.GetPriceIncrement(handle, price, direction);

    /// <summary>
    /// Returns the number of decimal digits needed for the increment of the first price range.
    /// </summary>
    /// <returns>The precision from 0 to 18; zero for <see cref="Empty"/>.</returns>
    public int GetPricePrecision() =>
        PriceIncrementsNative.GetPricePrecision(handle);

    /// <summary>
    /// Returns the number of decimal digits needed for the increment of the range of the given price.
    /// A price at a range limit belongs to the lower range.
    /// </summary>
    /// <param name="price">The price; <c>NaN</c> gives the precision of the first range.</param>
    /// <returns>The precision from 0 to 18.</returns>
    public int GetPricePrecision(double price) =>
        PriceIncrementsNative.GetPricePrecision(handle, price);

    /// <summary>
    /// Rounds the price to the nearest multiple of the increment; a tie goes to the even multiple.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <returns>The rounded price; <c>NaN</c> for <c>NaN</c>; the price itself if the increment is zero.</returns>
    public double RoundPrice(double price) =>
        PriceIncrementsNative.RoundPrice(handle, price);

    /// <summary>
    /// Rounds the price to a multiple of the increment in the given direction.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <param name="direction">The direction: negative rounds down (floor), positive rounds up (ceiling),
    /// zero rounds to the nearest multiple.</param>
    /// <returns>The rounded price; <c>NaN</c> for <c>NaN</c>; the price itself if the increment is zero.</returns>
    public double RoundPrice(double price, int direction) =>
        PriceIncrementsNative.RoundPrice(handle, price, direction);

    /// <summary>
    /// Rounds the price to a multiple of the increment with the given rounding mode.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <param name="roundingMode">The rounding mode.</param>
    /// <returns>The rounded price; <c>NaN</c> for <c>NaN</c>; the price itself if the increment is zero.</returns>
    /// <exception cref="ArgumentOutOfRangeException">If the rounding mode is not a defined value.</exception>
    /// <exception cref="ArithmeticException">If the mode is <see cref="RoundingMode.Unnecessary"/> and the price
    /// is not a multiple of the increment; the Java exception is the inner exception.</exception>
    public double RoundPrice(double price, RoundingMode roundingMode)
    {
        if (roundingMode < RoundingMode.Up || roundingMode > RoundingMode.Unnecessary)
        {
            throw new ArgumentOutOfRangeException(
                nameof(roundingMode),
                roundingMode,
                $"{nameof(RoundingMode)} has no value: {roundingMode}");
        }

        return PriceIncrementsNative.RoundPriceWithRoundingMode(handle, price, (int)roundingMode);
    }

    /// <summary>
    /// Returns the price moved by one increment in the given direction and rounded to the nearest multiple
    /// of the increment.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <param name="direction">The direction: negative decreases the price, positive increases it;
    /// zero is not allowed.</param>
    /// <returns>The new price; <c>NaN</c> for <c>NaN</c>; the price itself if the increment is zero.</returns>
    /// <exception cref="ArgumentException">If the direction is zero; the Java exception is the inner exception.
    /// </exception>
    public double IncrementPrice(double price, int direction) =>
        PriceIncrementsNative.IncrementPrice(handle, price, direction);

    /// <summary>
    /// Returns the price moved by the larger of the increment and the step in the given direction
    /// and rounded to the nearest multiple of the increment.
    /// </summary>
    /// <param name="price">The price.</param>
    /// <param name="direction">The direction: negative decreases the price, positive increases it;
    /// zero is not allowed.</param>
    /// <param name="step">The minimal step, a finite non-negative number; it is positive for any direction.</param>
    /// <returns>The new price; <c>NaN</c> for <c>NaN</c>; the price itself if the increment and the step are zero.
    /// </returns>
    /// <exception cref="ArgumentException">If the direction is zero or the step is negative or not finite;
    /// the Java exception is the inner exception.</exception>
    public double IncrementPrice(double price, int direction, double step) =>
        PriceIncrementsNative.IncrementPrice(handle, price, direction, step);

    /// <inheritdoc/>
    public bool Equals(PriceIncrements? other) =>
        other is not null && (ReferenceEquals(this, other) || GlossaryNative.ObjectEquals(handle, other.handle));

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is PriceIncrements other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (!hasHashCode)
        {
            hashCode = GlossaryNative.ObjectHashCode(handle);
            hasHashCode = true;
        }

        return hashCode;
    }

    /// <summary>
    /// Returns the text form of these price increments.
    /// </summary>
    /// <returns>The same string as <see cref="Text"/>.</returns>
    public override string ToString() =>
        Text;
}
