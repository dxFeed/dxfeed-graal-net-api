// <copyright file="MarketMaker.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Events.Market;

/// <summary>
/// Market maker event: a snapshot of the aggregated top quotes of a market participant, such as a market maker,
/// for a symbol. The market maker events of a symbol give the aggregated data of a price level or the best bid
/// and offer of the selected market makers at any moment.
/// <br/>
/// Each event is identified by the <see cref="ExchangeCode"/> and the <see cref="MarketMakerId"/>, which are packed
/// into the <see cref="Index"/>. A source with limited depth (for example, the top five price levels) represents each
/// level as a market maker with its own identifier (1, 2, 3 and so on).
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/market/MarketMaker.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.MarketMaker)]
public class MarketMaker : MarketEvent, IIndexedEvent
{
    /*
     * Index field contains exchange code and MMID.
     * This format is IMPLEMENTATION DETAILS, they are subject to change without notice:
     *   63..48   47..32   31..0
     * +--------+--------+------+
     * |        |Exchange| MMID |
     * +--------+--------+------+
     */

    // EXCHANGE values are char.
    private const int ExchangeMask = 0xFFFF;
    private const int ExchangeShift = 32;

    // MMID values are string in the ShortString format.
    private const long MmidMask = 0xFFFFFFFFL;
    private const int MmidShift = 0;

    private long index;

    /// <summary>
    /// Initializes a new instance of the <see cref="MarketMaker"/> class.
    /// </summary>
    public MarketMaker()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MarketMaker"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public MarketMaker(string? eventSymbol)
        : base(eventSymbol)
    {
    }

    /// <summary>
    /// Gets a source for this event.
    /// This method always returns <see cref="IndexedEventSource.DEFAULT"/>.
    /// </summary>
    public IndexedEventSource EventSource =>
        IndexedEventSource.DEFAULT;

    /// <inheritdoc/>
    public int EventFlags { get; set; }

    /// <summary>
    /// Gets or sets the unique per-symbol index of this market maker. The index is non-negative.
    /// Setting it also changes <see cref="ExchangeCode"/> and <see cref="MarketMakerId"/>,
    /// whose bits the index is made of.
    /// </summary>
    /// <exception cref="ArgumentException">If the index is negative.</exception>
    public long Index
    {
        get => index;
        set
        {
            if (value < 0)
            {
                throw new ArgumentException($"Negative index: {value}", nameof(value));
            }

            index = value;
        }
    }

    /// <summary>
    /// Gets the time of the last bid or ask change: the greater of <see cref="BidTime"/> and <see cref="AskTime"/>.
    /// Time is measured in milliseconds between the current time and midnight, January 1, 1970 UTC.
    /// </summary>
    public long Time =>
        Math.Max(BidTime, AskTime);

    /// <summary>
    /// Gets or sets the exchange code of this market maker event.
    /// Setting it changes the corresponding bits of the <see cref="Index"/>.
    /// </summary>
    /// <exception cref="ArgumentException">If the exchange code does not fit into 16 bits.</exception>
    public char ExchangeCode
    {
        get => (char)GetBits(index, ExchangeMask, ExchangeShift);
        set
        {
            StringUtil.CheckChar(value, ExchangeMask, "exchangeCode");
            index = SetBits(index, ExchangeMask, ExchangeShift, value);
        }
    }

    /// <summary>
    /// Gets or sets the market maker or another aggregate identifier of this market maker event, or <c>null</c>.
    /// The <see cref="Index"/> keeps up to 4 characters up to U+00FF: of a longer identifier only the last 4 are
    /// kept, as in Java. Setting it changes the corresponding bits of the <see cref="Index"/>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// If the identifier is longer than 8 characters or contains a character above U+00FF.
    /// </exception>
    public string? MarketMakerId
    {
        get => DecodeShortString(GetBits(index, MmidMask, MmidShift));
        set => index = SetBits(index, MmidMask, MmidShift, EncodeShortString(value));
    }

    /// <summary>
    /// Gets or sets the time of the last bid change.
    /// Time is measured in milliseconds between the current time and midnight, January 1, 1970 UTC.
    /// By default it is transmitted with seconds precision, so it is usually a multiple of 1000.
    /// </summary>
    public long BidTime { get; set; }

    /// <summary>
    /// Gets or sets the bid price.
    /// </summary>
    public double BidPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the bid size.
    /// </summary>
    public double BidSize { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the number of the individual bid orders in this market maker event.
    /// </summary>
    public long BidCount { get; set; }

    /// <summary>
    /// Gets or sets the time of the last ask change.
    /// Time is measured in milliseconds between the current time and midnight, January 1, 1970 UTC.
    /// By default it is transmitted with seconds precision, so it is usually a multiple of 1000.
    /// </summary>
    public long AskTime { get; set; }

    /// <summary>
    /// Gets or sets the ask price.
    /// </summary>
    public double AskPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the ask size.
    /// </summary>
    public double AskSize { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the number of the individual ask orders in this market maker event.
    /// </summary>
    public long AskCount { get; set; }

    /// <summary>
    /// Returns string representation of this market maker event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "MarketMaker{" + StringUtil.EncodeNullableString(EventSymbol) +
        ", eventTime=" + TimeFormat.Default.WithMillis().Format(EventTime) +
        ", source=" + EventSource +
        ", eventFlags=0x" + EventFlags.ToString("x", CultureInfo.InvariantCulture) +
        ", index=0x" + Index.ToString("x", CultureInfo.InvariantCulture) +
        ", time=" + TimeFormat.Default.WithMillis().Format(Time) +
        ", exchange=" + StringUtil.EncodeChar(ExchangeCode) +
        ", marketMaker='" + StringUtil.EncodeNullableString(MarketMakerId) + "'" +
        ", bidTime=" + TimeFormat.Default.WithMillis().Format(BidTime) +
        ", bidPrice=" + BidPrice.ToString(CultureInfo.InvariantCulture) +
        ", bidSize=" + BidSize.ToString(CultureInfo.InvariantCulture) +
        ", bidCount=" + BidCount.ToString(CultureInfo.InvariantCulture) +
        ", askTime=" + TimeFormat.Default.WithMillis().Format(AskTime) +
        ", askPrice=" + AskPrice.ToString(CultureInfo.InvariantCulture) +
        ", askSize=" + AskSize.ToString(CultureInfo.InvariantCulture) +
        ", askCount=" + AskCount.ToString(CultureInfo.InvariantCulture) +
        "}";

    private static long GetBits(long value, long mask, int shift) =>
        (value >> shift) & mask;

    private static long SetBits(long value, long mask, int shift, long bits) =>
        (value & ~(mask << shift)) | ((bits & mask) << shift);

    // The QDS ShortString encoding (Java EventUtil.encodeShortString): up to 8 characters up to U+00FF, one byte each,
    // the last character in the lowest byte; zero characters are skipped.
    private static long EncodeShortString(string? s)
    {
        if (s == null)
        {
            return 0;
        }

        if (s.Length > 8)
        {
            throw new ArgumentException($"The market maker is too long: {s.Length} characters", nameof(s));
        }

        long code = 0;
        foreach (var c in s)
        {
            if (c > 0xFF)
            {
                throw new ArgumentException("The market maker contains a character above U+00FF", nameof(s));
            }

            if (c != 0)
            {
                code = (code << 8) | c;
            }
        }

        return code;
    }

    // Java EventUtil.decodeShortString: zero code is null, zero bytes are skipped.
    private static string? DecodeShortString(long code)
    {
        if (code == 0)
        {
            return null;
        }

        var chars = new char[8];
        var length = 0;
        for (var shift = 56; shift >= 0; shift -= 8)
        {
            var c = (char)((code >> shift) & 0xFF);
            if (c != 0)
            {
                chars[length++] = c;
            }
        }

        return new string(chars, 0, length);
    }
}
