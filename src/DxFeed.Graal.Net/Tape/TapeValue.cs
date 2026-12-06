// <copyright file="TapeValue.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// The value of a field in a <see cref="TapeBatchRecord"/>: a number, a string, or the value of a field that is not
/// set. The default value is <see cref="Null"/>.
/// </summary>
public readonly struct TapeValue : IEquatable<TapeValue>
{
    private readonly long _number;
    private readonly string? _text;

    private TapeValue(long number, string? text)
    {
        _number = number;
        _text = text;
    }

    /// <summary>
    /// Gets the value of a field that is not set: the null string of a <c>UTF_CHAR_ARRAY</c> field, 0 for the others.
    /// It is the same as the number 0.
    /// </summary>
    public static TapeValue Null => default;

    /// <summary>
    /// Gets the number of a numeric value, 0 for a string and for <see cref="Null"/>.
    /// </summary>
    public long Number => _text == null ? _number : 0;

    /// <summary>
    /// Gets the string of a string value, <c>null</c> for a number and for <see cref="Null"/>.
    /// </summary>
    public string? Text => _text;

    /// <summary>
    /// Returns whether two values are equal.
    /// </summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><c>true</c> if the values are equal.</returns>
    public static bool operator ==(TapeValue left, TapeValue right) =>
        left.Equals(right);

    /// <summary>
    /// Returns whether two values differ.
    /// </summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><c>true</c> if the values differ.</returns>
    public static bool operator !=(TapeValue left, TapeValue right) =>
        !left.Equals(right);

    /// <summary>
    /// Creates a number: the raw value of a <c>LONG</c>, <c>TIME_MILLIS</c> or <c>WIDE_DECIMAL</c> field, as
    /// <see cref="TapeWriter.SetLong"/> takes it, or the int of the other fields that <see cref="TapeWriter.SetInt"/>
    /// takes, from <see cref="int.MinValue"/> to <see cref="int.MaxValue"/>. A batch record takes the raw value of a
    /// decimal field only, not a double.
    /// </summary>
    /// <param name="number">The number.</param>
    /// <returns>The value.</returns>
    public static TapeValue FromNumber(long number) =>
        new(number, null);

    /// <summary>
    /// Creates a string of a <c>UTF_CHAR_ARRAY</c>, <c>UTF_CHAR</c> or <c>SHORT_STRING</c> field, as
    /// <see cref="TapeWriter.SetString"/> takes it: <c>""</c> is the empty string, <c>null</c> is <see cref="Null"/>.
    /// </summary>
    /// <param name="text">The string, or <c>null</c>.</param>
    /// <returns>The value.</returns>
    public static TapeValue FromString(string? text) =>
        new(0, text);

    /// <inheritdoc/>
    public bool Equals(TapeValue other) =>
        _number == other._number && string.Equals(_text, other._text, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is TapeValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        _text == null ? _number.GetHashCode() : StringComparer.Ordinal.GetHashCode(_text);

    /// <summary>
    /// Returns the string representation of the value: the number, or the string in quotes.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        _text != null ? "\"" + _text + "\"" : _number.ToString(CultureInfo.InvariantCulture);
}
