// <copyright file="CandleDataType.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Events.Candles;

/// <summary>
/// Candle data type attribute of <see cref="CandleSymbol"/> defines which types of data shall be used
/// for candles aggregation. This attribute is designed as an open-ended replacement
/// for the <see cref="CandleSession"/> attribute: besides the predefined data types, any other value is kept as is.
/// <br/>
/// This attribute is encoded in a symbol string with
/// <see cref="MarketEventSymbols.GetAttributeStringByKey"/>,
/// <see cref="MarketEventSymbols.ChangeAttributeStringByKey"/> and
/// <see cref="MarketEventSymbols.RemoveAttributeStringByKey"/> methods.
/// The key to use with these methods is available via <see cref="AttributeKey"/> constant.
/// The value that this key shall be set to is equal to the corresponding <see cref="ToString"/>.
/// <br/>
/// For more details see <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/candle/CandleDataType.html">Javadoc</a>.
/// </summary>
public sealed class CandleDataType : ICandleSymbolProperty
{
    // Elements Must Be Ordered By Access. Ignored, it is necessary to observe the order of initialization.
#pragma warning disable SA1202

    /// <summary>
    /// The attribute key that is used to store the value of <see cref="CandleDataType"/> in
    /// a symbol string using methods of <see cref="MarketEventSymbols"/> class.
    /// The value of this constant is "dt", which is an abbreviation for "data type".
    /// The value that this key shall be set to is equal to the corresponding <see cref="ToString"/>.
    /// </summary>
    public const string AttributeKey = "dt";

    /// <summary>
    /// Aggregation rules are defined per data source (for example, an exchange).
    /// </summary>
    public static readonly CandleDataType Source = new("source");

    /// <summary>
    /// Selected types of data are identical to those used for <see cref="CandleSession.Regular"/>.
    /// </summary>
    public static readonly CandleDataType Tho = new("tho");

    /// <summary>
    /// All valid time and sales or quotes are used to build candles.
    /// </summary>
    public static readonly CandleDataType All = new("all");

    /// <summary>
    /// All valid time and sales or quotes from the regular trading hours (not marked as extended trading hours)
    /// are used to build candles.
    /// </summary>
    public static readonly CandleDataType Rth = new("rth");

    /// <summary>
    /// All valid time and sales or quotes from the extended trading hours are used to build candles.
    /// </summary>
    public static readonly CandleDataType Eth = new("eth");

    /// <summary>
    /// The data type is selected by a chart server. It is represented by an empty string.
    /// </summary>
    public static readonly CandleDataType Undefined = new(string.Empty);

    /// <summary>
    /// Default data type is <see cref="Undefined"/>.
    /// A symbol with the default data type has no data type attribute.
    /// </summary>
    public static readonly CandleDataType Default = Undefined;

    private static readonly CandleDataType[] CanonicalDataTypes = { Source, Tho, All, Rth, Eth, Undefined };
#pragma warning restore SA1202

    private CandleDataType(string value) =>
        Value = value;

    /// <summary>
    /// Gets the string representation of this data type attribute.
    /// Typically, it is a lower case string that corresponds to its name.
    /// For example, <see cref="Tho"/> is represented as "tho".
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Parses string representation of candle data type attribute into object.
    /// Any string that was returned by <see cref="ToString"/> can be parsed.
    /// The case is significant: the predefined data types are recognized only in lower case,
    /// and any other string is kept as a data type of its own.
    /// A <c>null</c> or empty string is parsed as <see cref="Default"/>.
    /// </summary>
    /// <param name="s">The string representation of candle data type.</param>
    /// <returns>The candle data type attribute.</returns>
    public static CandleDataType Parse(string? s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return Default;
        }

        foreach (var type in CanonicalDataTypes)
        {
            if (type.Value.Equals(s, StringComparison.Ordinal))
            {
                return type;
            }
        }

        return new CandleDataType(s!);
    }

    /// <summary>
    /// Gets candle data type of the given candle symbol string.
    /// The result is <see cref="Default"/> if the symbol does not have candle data type attribute.
    /// </summary>
    /// <param name="symbol">The candle symbol string.</param>
    /// <returns>The candle data type attribute of the given candle symbol string.</returns>
    public static CandleDataType GetAttributeForSymbol(string? symbol)
    {
        var s = MarketEventSymbols.GetAttributeStringByKey(symbol, AttributeKey);
        return s == null ? Default : Parse(s);
    }

    /// <summary>
    /// Normalizes candle symbol string with representation of the candle data type attribute:
    /// the attribute of the <see cref="Default"/> data type is removed, any other value is kept as is.
    /// </summary>
    /// <param name="symbol">The candle symbol string.</param>
    /// <returns>
    /// Returns candle symbol string with the normalized representation of the candle data type attribute.
    /// </returns>
    public static string? NormalizeAttributeForSymbol(string? symbol)
    {
        var a = MarketEventSymbols.GetAttributeStringByKey(symbol, AttributeKey);
        if (a == null)
        {
            return symbol;
        }

        return Default.Equals(Parse(a))
            ? MarketEventSymbols.RemoveAttributeStringByKey(symbol, AttributeKey)
            : symbol;
    }

    /// <summary>
    /// Returns candle event symbol string with this candle data type attribute set.
    /// </summary>
    /// <param name="symbol">The original candle event symbol.</param>
    /// <returns>The candle event symbol string with this candle data type attribute set.</returns>
    public string? ChangeAttributeForSymbol(string? symbol) =>
        Default.Equals(this)
            ? MarketEventSymbols.RemoveAttributeStringByKey(symbol, AttributeKey)
            : MarketEventSymbols.ChangeAttributeStringByKey(symbol, AttributeKey, ToString());

    /// <summary>
    /// Internal method that initializes attribute in the candle symbol.
    /// </summary>
    /// <param name="candleSymbol">The candle symbol.</param>
    /// <exception cref="InvalidOperationException">If used outside of internal initialization logic.</exception>
    public void CheckInAttribute(CandleSymbol candleSymbol)
    {
        if (candleSymbol.DataType != null)
        {
            throw new InvalidOperationException("Already initialized");
        }

        candleSymbol.DataType = this;
    }

    /// <summary>
    /// Determines whether the specified object is equal to the current object.
    /// Candle data types are equal when their <see cref="Value"/> strings are equal (case-sensitive).
    /// </summary>
    /// <param name="obj">The object to compare with the current object.</param>
    /// <returns><c>true</c> if the specified object is equal to the current object; otherwise, <c>false</c>.</returns>
    public override bool Equals(object? obj) =>
        ReferenceEquals(this, obj) ||
        (obj is CandleDataType that && Value.Equals(that.Value, StringComparison.Ordinal));

    /// <summary>
    /// Returns a hash code value for this object.
    /// </summary>
    /// <returns>A hash code value for this object.</returns>
    public override int GetHashCode() =>
        StringComparer.Ordinal.GetHashCode(Value);

    /// <summary>
    /// Returns string representation of this candle data type attribute.
    /// It is the same as <see cref="Value"/>. For example, <see cref="Tho"/> is represented as "tho",
    /// and <see cref="Undefined"/> as an empty string.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        Value;

    /// <summary>
    /// Returns full string representation of this candle data type attribute.
    /// It is contains attribute key and its value.
    /// For example, the full string representation of <see cref="Tho"/> is "dt=tho".
    /// </summary>
    /// <returns>The string representation.</returns>
    public string ToFullString() =>
        $"{AttributeKey}={Value}";
}
