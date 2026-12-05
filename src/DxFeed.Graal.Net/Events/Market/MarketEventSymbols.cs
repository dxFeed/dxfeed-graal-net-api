// <copyright file="MarketEventSymbols.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DxFeed.Graal.Net.Events.Market;

/// <summary>
/// Helper class to compose and parse symbols for market events.
///
/// <h3>Regional symbols</h3>
///
/// Regional symbol subscription receives events only from a designated exchange, marketplace, or venue
/// instead of receiving composite events from all venues (by default). Regional symbol is composed from a
/// <i>base symbol</i>, ampersand character ('&amp;'), and an exchange code character. For example,
/// <ul>
/// <li>"SPY" is the symbol for composite events for SPDR S&amp;P 500 ETF from all exchanges,</li>
/// <li>"SPY&amp;N" is the symbol for event for SPDR S&amp;P 500 ETF that originate only from NYSE marketplace.</li>
/// </ul>
///
/// <h3>Symbol attributes</h3>
///
/// Market event symbols can have a number of attributes attached to then in curly braces
/// with "&lt;key&gt;=&lt;value&gt;" paris separated by commas. For example,
/// <ul>
/// <li>"SPY{price=bid}" is the market symbol "SPY" with an attribute key "price" set to value "bid".</li>
/// <li>"SPY(=5m,tho=true}" is the market symbol "SPY" with two attributes. One has an empty key and
/// value "5m", while the other has key "tho" and value "true".</li>
/// </ul>
/// The methods in this class always maintain attribute keys in alphabetic order.
/// <br/>
/// For more details see <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/market/MarketEventSymbols.html">Javadoc</a>.
/// </summary>
public static class MarketEventSymbols
{
    /// <summary>
    /// The regular expression (a character class) that all exchange codes of regional events must match.
    /// The value of this constant is "[0-9A-Za-z]".
    /// </summary>
    public const string ExchangesPattern = "[0-9A-Za-z]";

    /// <summary>
    /// All exchange codes that match <see cref="ExchangesPattern"/>, in the order of their character codes.
    /// </summary>
    public const string SupportedExchanges = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    /// <summary>
    /// Default exchange codes (if no overrides are specified): the upper case letters from 'A' to 'Z'.
    /// </summary>
    public const string DefaultExchanges = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private const char ExchangeSeparator = '&';
    private const char AttributesOpen = '{';
    private const char AttributesClose = '}';
    private const char AttributesSeparator = ',';
    private const char AttributeValue = '=';

    /// <summary>
    /// Checks if the specified symbol has the exchange code specification.
    /// The result is <c>false</c> if symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The specified symbol.</param>
    /// <returns>Returns <c>true</c> is the specified symbol has the exchange code specification.</returns>
    public static bool HasExchangeCode(string? symbol) =>
        symbol != null && HasExchangeCodeInternal(symbol, GetLengthWithoutAttributesInternal(symbol));

    /// <summary>
    /// Returns exchange code of the specified symbol or <c>'\0'</c> if none is defined.
    /// The result is <c>'\0'</c> if symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The specified symbol.</param>
    /// <returns>Returns exchange code of the specified symbol or <c>'\0'</c> if none is defined.</returns>
    public static char GetExchangeCode(string? symbol) =>
        (char)(HasExchangeCode(symbol)
            ? symbol![GetLengthWithoutAttributesInternal(symbol) - 1]
            : 0);

    /// <summary>
    /// Changes exchange code of the specified symbol or removes it
    /// if new exchange code is <c>'\0'</c>.
    /// The result is <c>null</c> if old symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The old symbol.</param>
    /// <param name="exchangeCode">The new exchange code.</param>
    /// <returns>Returns new symbol with the changed exchange code.</returns>
    public static string? ChangeExchangeCode(string? symbol, char exchangeCode)
    {
        if (symbol == null)
        {
            return exchangeCode == 0
                ? null
                : $"{ExchangeSeparator}{exchangeCode}";
        }

        var i = GetLengthWithoutAttributesInternal(symbol);
        var result = exchangeCode == 0
            ? GetBaseSymbolInternal(symbol, i)
            : GetBaseSymbolInternal(symbol, i) + $"{ExchangeSeparator}{exchangeCode}";
        return i == symbol.Length
            ? result
            : string.Concat(result, symbol.Substring(i));
    }

    /// <summary>
    /// Returns base symbol without exchange code and attributes.
    /// The result is <c>null</c> if symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The specified symbol.</param>
    /// <returns>Returns base symbol without exchange code and attributes.</returns>
    public static string? GetBaseSymbol(string? symbol)
    {
        if (symbol == null)
        {
            return null;
        }

        return GetBaseSymbolInternal(symbol, GetLengthWithoutAttributesInternal(symbol));
    }

    /// <summary>
    /// Changes base symbol while leaving exchange code and attributes intact.
    /// The result is <c>null</c> if old symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The old symbol.</param>
    /// <param name="baseSymbol">The new base symbol.</param>
    /// <returns>
    /// Returns new symbol with new base symbol and old symbol's exchange code and attributes.
    /// </returns>
    public static string ChangeBaseSymbol(string? symbol, string baseSymbol)
    {
        if (symbol == null)
        {
            return baseSymbol;
        }

        var i = GetLengthWithoutAttributesInternal(symbol);
        if (HasExchangeCodeInternal(symbol, i))
        {
            return $"{baseSymbol}{ExchangeSeparator}{symbol[i - 1]}{symbol.Substring(i)}";
        }

        return i == symbol.Length
            ? baseSymbol
            : string.Concat(baseSymbol, symbol.Substring(i));
    }

    /// <summary>
    /// Checks if the specified symbol has any attributes.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>Returns <c>true</c> if the specified symbol has any attributes.</returns>
    public static bool HasAttributes(string? symbol) =>
        symbol != null && GetLengthWithoutAttributesInternal(symbol) < symbol.Length;

    /// <summary>
    /// Returns value of the attribute with the specified key.
    /// The result is <c>null</c> if attribute with the specified key is not found.
    /// The result is <c>null</c> if symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <param name="key">The attribute key.</param>
    /// <returns>Returns value of the attribute with the specified key.</returns>
    /// <exception cref="ArgumentNullException">If key is null.</exception>
    public static string? GetAttributeStringByKey(string? symbol, string key)
    {
        if (key == null)
        {
            throw new ArgumentNullException(nameof(key));
        }

        if (symbol == null)
        {
            return null;
        }

        return GetAttributeInternal(symbol, GetLengthWithoutAttributesInternal(symbol), key);
    }

    /// <summary>
    /// Changes value of one attribute value while leaving exchange code and other attributes intact.
    /// The <c>null</c> symbol is interpreted as empty one by this method.
    /// </summary>
    /// <param name="symbol">The old symbol.</param>
    /// <param name="key">The attribute key.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>
    /// Returns new symbol with key attribute with the specified value and everything else from the old symbol.
    /// </returns>
    /// <exception cref="ArgumentNullException">If key is null.</exception>
    public static string? ChangeAttributeStringByKey(string? symbol, string? key, string? value)
    {
        if (key == null)
        {
            throw new ArgumentNullException(nameof(key));
        }

        if (symbol == null)
        {
            return value == null
                ? null
                : $"{AttributesOpen}{key}{AttributeValue}{value}{AttributesClose}";
        }

        var i = GetLengthWithoutAttributesInternal(symbol);
        if (i == symbol.Length)
        {
            return value == null
                ? symbol
                : $"{symbol}{AttributesOpen}{key}{AttributeValue}{value}{AttributesClose}";
        }

        return value == null
            ? RemoveAttributeInternal(symbol, i, key)
            : AddAttributeInternal(symbol, i, key, value);
    }

    /// <summary>
    /// Removes one attribute with the specified key while leaving exchange code and other attributes intact.
    /// The result is <c>null</c> if symbol is <c>null</c>.
    /// </summary>
    /// <param name="symbol">The old symbol.</param>
    /// <param name="key">The attribute key.</param>
    /// <returns>Returns new symbol without the specified key and everything else from the old symbol.</returns>
    /// <exception cref="ArgumentNullException">If key is null.</exception>
    public static string? RemoveAttributeStringByKey(string? symbol, string? key)
    {
        if (key == null)
        {
            throw new ArgumentNullException(nameof(key));
        }

        if (symbol == null)
        {
            return null;
        }

        return RemoveAttributeInternal(symbol, GetLengthWithoutAttributesInternal(symbol), key);
    }

    /// <summary>
    /// Builds canonical spread symbol for specified spread components.
    /// The canonical representation uses special prefix, leg ordering and formatting:
    /// the legs go by ratio from the largest to the smallest, and the legs with the same ratio go by symbol
    /// (in reverse order for a negative ratio), as in "=2*A+B-C".
    /// <br/>
    /// Spread legs with zero ratio are ignored (not included in the spread symbol).
    /// If spread is empty then empty string (with zero length) is returned.
    /// If spread consists of one leg with ratio of 1 then pure leg symbol is returned.
    /// <br/>
    /// A ratio is printed as an integer when it is one, otherwise as Java <c>Double.toString</c> prints it,
    /// for example "0.5", "1.0E-5" or "3.0E9". Legs with <see cref="double.NaN"/> ratio go last, by symbol.
    /// </summary>
    /// <param name="spread">The map of spread leg symbols to their ratios in the spread.</param>
    /// <returns>The canonical spread symbol for specified spread components.</returns>
    /// <exception cref="ArgumentNullException">If spread is null.</exception>
    /// <example>
    /// <code>
    /// var spread = new Dictionary&lt;string, double&gt; { ["AAPL"] = 1, ["MSFT"] = -1 };
    /// MarketEventSymbols.BuildSpreadSymbol(spread); // "=AAPL-MSFT"
    /// </code>
    /// </example>
    public static string BuildSpreadSymbol(IReadOnlyDictionary<string, double> spread)
    {
        if (spread == null)
        {
            throw new ArgumentNullException(nameof(spread));
        }

        var legs = spread.Where(leg => leg.Value != 0).ToList();
        if (legs.Count == 0)
        {
            return string.Empty;
        }

        if (legs.Count == 1 && legs[0].Value == 1)
        {
            return legs[0].Key;
        }

        legs.Sort(CompareSpreadLegs);
        var sb = new StringBuilder("=");
        foreach (var leg in legs)
        {
            var ratio = leg.Value;
            if (ratio < 0)
            {
                sb.Append('-');
            }
            else if (sb.Length > 1)
            {
                sb.Append('+'); // Plus only when not first.
            }

            ratio = Math.Abs(ratio);
            if (ratio != 1)
            {
                // Java prints the ratio as an int when the (int) cast keeps its value.
                sb.Append(ratio <= int.MaxValue && ratio == Math.Truncate(ratio)
                    ? ((int)ratio).ToString(CultureInfo.InvariantCulture)
                    : JavaDoubleToString(ratio));
                sb.Append('*');
            }

            sb.Append(leg.Key);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Returns string with all exchange codes matching the specified character class,
    /// in the order of their character codes. For greater flexibility, the outer square brackets
    /// in the character class can be omitted: "A-C" is the same as "[A-C]".
    /// The character class uses the syntax of .NET regular expressions.
    /// </summary>
    /// <param name="characterClass">The regular expression character class.</param>
    /// <returns>All exchange codes matching the specified character class.</returns>
    /// <exception cref="ArgumentNullException">If character class is null.</exception>
    /// <exception cref="ArgumentException">
    /// If the character class is not a valid regular expression,
    /// or if it matches a character that violates <see cref="ExchangesPattern"/>.
    /// </exception>
    /// <example>
    /// <code>
    /// MarketEventSymbols.GetExchangesByPattern("A-C"); // "ABC"
    /// MarketEventSymbols.GetExchangesByPattern(@"\d"); // "0123456789"
    /// </code>
    /// </example>
    public static string GetExchangesByPattern(string characterClass)
    {
        if (characterClass == null)
        {
            throw new ArgumentNullException(nameof(characterClass));
        }

        if (characterClass.Length == 0)
        {
            return string.Empty;
        }

        var pattern = characterClass[0] != '[' && characterClass[0] != '\\'
            ? $"[{characterClass}]"
            : characterClass;
        Regex regex;
        try
        {
            // Matches the whole string, as Java Matcher.matches does.
            regex = new Regex($@"\A(?:{pattern})\z", RegexOptions.CultureInvariant);
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException(
                $"Invalid character class: {characterClass}: {e.Message}",
                nameof(characterClass),
                e);
        }

        var exchanges = new StringBuilder();
        var unsupportedExchanges = new List<char>();
        for (var c = (char)0; c <= 127; c++)
        {
            if (!regex.IsMatch(c.ToString()))
            {
                continue;
            }

            exchanges.Append(c);
            if (SupportedExchanges.IndexOf(c) < 0)
            {
                unsupportedExchanges.Add(c);
            }
        }

        if (unsupportedExchanges.Count > 0)
        {
            throw new ArgumentException(
                $"Unsupported exchange codes: {string.Join(", ", unsupportedExchanges)}",
                nameof(characterClass));
        }

        return exchanges.ToString();
    }

    private static bool HasExchangeCodeInternal(string symbol, int length) =>
        length >= 2 && symbol[length - 2] == ExchangeSeparator;

    private static string GetBaseSymbolInternal(string symbol, int length) =>
        HasExchangeCodeInternal(symbol, length)
            ? symbol.Substring(0, length - 2)
            : symbol.Substring(0, length);

    private static bool HasAttributesInternal(string symbol, int length)
    {
        if (length >= 3 && symbol[length - 1] == AttributesClose)
        {
            var i = symbol.LastIndexOf(AttributesOpen, length - 2);
            return i >= 0 && i < length - 1;
        }

        return false;
    }

    private static int GetLengthWithoutAttributesInternal(string symbol)
    {
        var length = symbol.Length;
        return HasAttributesInternal(symbol, length) ? symbol.LastIndexOf(AttributesOpen) : length;
    }

    private static string? GetKeyInternal(string symbol, int i)
    {
        var val = symbol.IndexOf(AttributeValue, i);
        return val < 0 ? null : symbol.Substring(i, val - i);
    }

    private static int GetNextKeyInternal(string symbol, int i)
    {
        var val = symbol.IndexOf(AttributeValue, i) + 1;
        var sep = symbol.IndexOf(AttributesSeparator, val);
        return sep < 0 ? symbol.Length : sep + 1;
    }

    private static string GetValueInternal(string symbol, int i, int j)
    {
        var startPos = symbol.IndexOf(AttributeValue, i) + 1;
        var endPos = j - 1;
        return symbol.Substring(startPos, endPos - startPos);
    }

    private static string DropKeyAndValueInternal(string symbol, int length, int i, int j)
    {
        string result;
        if (j == symbol.Length)
        {
            result = i == length + 1
                ? symbol.Substring(0, length)
                : string.Concat(symbol.Substring(0, i - 1), symbol.Substring(j - 1));
        }
        else
        {
            result = string.Concat(symbol.Substring(0, i), symbol.Substring(j));
        }

        return result;
    }

    private static string? GetAttributeInternal(string symbol, int length, string key)
    {
        if (length == symbol.Length)
        {
            return null;
        }

        var i = length + 1;
        while (i < symbol.Length)
        {
            var cur = GetKeyInternal(symbol, i);
            if (cur == null)
            {
                break;
            }

            var j = GetNextKeyInternal(symbol, i);
            if (key.Equals(cur, StringComparison.Ordinal))
            {
                return GetValueInternal(symbol, i, j);
            }

            i = j;
        }

        return null;
    }

    private static string RemoveAttributeInternal(string symbol, int length, string key)
    {
        if (length == symbol.Length)
        {
            return symbol;
        }

        var i = length + 1;
        while (i < symbol.Length)
        {
            var cur = GetKeyInternal(symbol, i);
            if (cur == null)
            {
                break;
            }

            var j = GetNextKeyInternal(symbol, i);
            if (key.Equals(cur, StringComparison.Ordinal))
            {
                symbol = DropKeyAndValueInternal(symbol, length, i, j);
            }
            else
            {
                i = j;
            }
        }

        return symbol;
    }

    private static string AddAttributeInternal(string symbol, int length, string key, string value)
    {
        if (length == symbol.Length)
        {
            return $"{symbol}{AttributesOpen}{key}{AttributeValue}{value}{AttributesClose}";
        }

        string attr;
        var i = length + 1;
        var added = false;
        while (i < symbol.Length)
        {
            var cur = GetKeyInternal(symbol, i);
            if (cur == null)
            {
                break;
            }

            var j = GetNextKeyInternal(symbol, i);
            var cmp = string.Compare(cur, key, StringComparison.Ordinal);
            switch (cmp)
            {
                case 0 when added:
                    // Drop, since we've already added this key.
                    symbol = DropKeyAndValueInternal(symbol, length, i, j);
                    break;
                case 0:
                    // Replace value.
                    attr = $"{key}{AttributeValue}{value}";
                    symbol = symbol.Substring(0, i) + attr + symbol.Substring(j - 1);
                    added = true;
                    i += key.Length + value.Length + 2;
                    break;
                case > 0 when !added:
                    // Insert value here.
                    attr = $"{key}{AttributeValue}{value}{AttributesSeparator}";
                    symbol = symbol.Substring(0, i) + attr + symbol.Substring(i);
                    added = true;
                    i += key.Length + value.Length + 2;
                    break;
                default:
                    i = j;
                    break;
            }
        }

        // Change this condition so that it does not always evaluate to 'false'. False positive.
#pragma warning disable S2583
        attr = $"{AttributesSeparator}{key}{AttributeValue}{value}";
        return added
            ? symbol
            : symbol.Substring(0, i - 1) + attr + symbol.Substring(i - 1);
#pragma warning restore S2583
    }

    // Java SpreadLeg.compareTo: a larger ratio first, equal ratios by symbol (in reverse order for a negative ratio).
    // NaN ratios, which Java can not order, go last, by symbol, so that the order stays strict.
    private static int CompareSpreadLegs(KeyValuePair<string, double> a, KeyValuePair<string, double> b)
    {
        var aIsNaN = double.IsNaN(a.Value);
        if (aIsNaN != double.IsNaN(b.Value))
        {
            return aIsNaN ? 1 : -1;
        }

        if (!aIsNaN && a.Value != b.Value)
        {
            return a.Value > b.Value ? -1 : 1;
        }

        var bySymbol = string.CompareOrdinal(a.Key, b.Key);
        return aIsNaN || a.Value >= 0 ? bySymbol : -bySymbol;
    }

    // Formats a positive double as Java Double.toString does: the shortest digits that round-trip,
    // in plain notation ("0.001", "100.5") when 1e-3 <= d < 1e7, otherwise in scientific notation ("1.0E-5", "3.0E9").
    private static string JavaDoubleToString(double d)
    {
        if (double.IsNaN(d))
        {
            return "NaN";
        }

        if (double.IsPositiveInfinity(d))
        {
            return "Infinity";
        }

        // The shortest of 15, 16 and 17 significant digits that round-trips: "R" alone gives 17 digits
        // on .NET Framework when 16 suffice.
        var r = d.ToString("G15", CultureInfo.InvariantCulture);
        for (var precision = 16; precision <= 17 && double.Parse(r, CultureInfo.InvariantCulture) != d; precision++)
        {
            r = d.ToString("G" + precision.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        var e = r.IndexOf('E');
        var exponent = e < 0
            ? 0
            : int.Parse(r.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var mantissa = e < 0 ? r : r.Substring(0, e);
        var dot = mantissa.IndexOf('.');
        var digits = dot < 0 ? mantissa : mantissa.Remove(dot, 1);

        // The value is 0.<digits> * 10^point.
        var point = (dot < 0 ? mantissa.Length : dot) + exponent;
        var significant = digits.TrimStart('0');
        point -= digits.Length - significant.Length;
        digits = significant.TrimEnd('0');
        if (digits.Length == 0)
        {
            return "0.0";
        }

        if (point is >= -2 and <= 7)
        {
            if (point <= 0)
            {
                return $"0.{new string('0', -point)}{digits}";
            }

            return point >= digits.Length
                ? $"{digits}{new string('0', point - digits.Length)}.0"
                : $"{digits.Substring(0, point)}.{digits.Substring(point)}";
        }

        var fraction = digits.Length > 1 ? digits.Substring(1) : "0";
        return $"{digits[0]}.{fraction}E{(point - 1).ToString(CultureInfo.InvariantCulture)}";
    }
}
