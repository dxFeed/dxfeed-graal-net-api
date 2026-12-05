// <copyright file="OrderImbalance.cs" company="Devexperts LLC">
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
/// Order imbalance event: the order book statistics during auctions, such as the paired and imbalance sizes
/// at the reference price, the near and far prices, the side of the imbalance and the type of the auction.
/// <br/>
/// The event comes from an <see cref="EventSource"/>: the order sources that publish it are those for which
/// <see cref="OrderSource.IsPublishable"/> of <c>typeof(OrderImbalance)</c> is <c>true</c>.
/// It is neither a lasting nor an indexed event.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/market/OrderImbalance.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.OrderImbalance)]
public class OrderImbalance : MarketEvent
{
    /// <summary>
    /// Maximum allowed sequence value.
    /// <seealso cref="Sequence"/>
    /// </summary>
    public const int MaxSequence = (1 << 22) - 1;

    /*
     * Flags property has several significant bits that are packed into an integer in the following way:
     *   31..6        5..3            2..0
     * +--------+--------------+----------------+
     * |        | Auction Type | Imbalance Side |
     * +--------+--------------+----------------+
     */

    // IMBALANCE_SIDE values are taken from the ImbalanceSide enum.
    private const int ImbalanceSideMask = 0x07;
    private const int ImbalanceSideShift = 0;

    // AUCTION_TYPE values are taken from the AuctionType enum.
    private const int AuctionTypeMask = 0x07;
    private const int AuctionTypeShift = 3;

    private OrderSource eventSource = OrderSource.DEFAULT;

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderImbalance"/> class.
    /// </summary>
    public OrderImbalance()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderImbalance"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public OrderImbalance(string? eventSymbol)
        : base(eventSymbol)
    {
    }

    /// <summary>
    /// Gets or sets the order source of this event. The default is <see cref="OrderSource.DEFAULT"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">If the source is <c>null</c>.</exception>
    public OrderSource EventSource
    {
        get => eventSource;
        set => eventSource = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the time and the sequence of this event packed into one number: the time in seconds since
    /// the Unix epoch in the higher 32 bits, then the milliseconds part of the time (bits 22 to 31)
    /// and the <see cref="Sequence"/> (bits 0 to 21).
    /// <b>Do not set this value directly.</b>
    /// Change <see cref="Time"/> and/or <see cref="Sequence"/>.
    /// </summary>
    public long TimeSequence { get; set; }

    /// <summary>
    /// Gets or sets the time of this order imbalance event.
    /// Time is measured in milliseconds between the current time and midnight, January 1, 1970 UTC.
    /// </summary>
    public long Time
    {
        get => ((TimeSequence >> 32) * 1000) + ((TimeSequence >> 22) & 0x3ff);
        set => TimeSequence = ((long)TimeUtil.GetSecondsFromTime(value) << 32) |
                              ((long)TimeUtil.GetMillisFromTime(value) << 22) | (uint)Sequence;
    }

    /// <summary>
    /// Gets or sets the sequence number of this event to distinguish the order imbalance events that have the same
    /// <see cref="Time"/>. This sequence number does not have to be unique and does not need to be sequential.
    /// Sequence can range from 0 to <see cref="MaxSequence"/>.
    /// </summary>
    /// <exception cref="ArgumentException">If the sequence is out of range.</exception>
    public int Sequence
    {
        get => (int)TimeSequence & MaxSequence;
        set
        {
            if (value is < 0 or > MaxSequence)
            {
                throw new ArgumentException($"Sequence({value}) is < 0 or > MaxSequence({MaxSequence})", nameof(value));
            }

            TimeSequence = (TimeSequence & ~MaxSequence) | (uint)value;
        }
    }

    /// <summary>
    /// Gets or sets the reference price: the price for which the paired and imbalance sizes are calculated.
    /// Usually it is the consolidated last sale price before the auction or the imbalance event started.
    /// </summary>
    public double RefPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the paired size: the total number of shares eligible to be matched at the reference price.
    /// </summary>
    public double PairedSize { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the imbalance size: the number of shares not matched at the reference price.
    /// </summary>
    public double ImbalanceSize { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the near price: a hypothetical price at which all the interest (all the orders) on the book
    /// could trade if the closure happened now, including the auction and imbalance offset interest.
    /// </summary>
    public double NearPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the far price: a hypothetical price at which only the auction interest (all the auction orders)
    /// on the book could trade if the closure happened now. It is usually further from the reference price than
    /// the near price.
    /// </summary>
    public double FarPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the side of this imbalance.
    /// </summary>
    public ImbalanceSide ImbalanceSide
    {
        get => ImbalanceSideExt.ValueOf(BitUtil.GetBits(Flags, ImbalanceSideMask, ImbalanceSideShift));
        set => Flags = BitUtil.SetBits(Flags, ImbalanceSideMask, ImbalanceSideShift, (int)value);
    }

    /// <summary>
    /// Gets or sets the type of the auction.
    /// </summary>
    public AuctionType AuctionType
    {
        get => AuctionTypeExt.ValueOf(BitUtil.GetBits(Flags, AuctionTypeMask, AuctionTypeShift));
        set => Flags = BitUtil.SetBits(Flags, AuctionTypeMask, AuctionTypeShift, (int)value);
    }

    /// <summary>
    /// Gets or sets the implementation-specific flags: the <see cref="ImbalanceSide"/> and the
    /// <see cref="AuctionType"/>.
    /// </summary>
    internal int Flags { get; set; }

    /// <summary>
    /// Returns string representation of this order imbalance event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "OrderImbalance{" + StringUtil.EncodeNullableString(EventSymbol) +
        ", eventTime=" + TimeFormat.Default.WithMillis().Format(EventTime) +
        ", source=" + EventSource +
        ", time=" + TimeFormat.Default.WithMillis().Format(Time) +
        ", sequence=" + Sequence.ToString(CultureInfo.InvariantCulture) +
        ", refPrice=" + RefPrice.ToString(CultureInfo.InvariantCulture) +
        ", pairedSize=" + PairedSize.ToString(CultureInfo.InvariantCulture) +
        ", imbalanceSize=" + ImbalanceSize.ToString(CultureInfo.InvariantCulture) +
        ", nearPrice=" + NearPrice.ToString(CultureInfo.InvariantCulture) +
        ", farPrice=" + FarPrice.ToString(CultureInfo.InvariantCulture) +
        ", imbalanceSide=" + ImbalanceSide +
        ", auctionType=" + AuctionType +
        "}";
}
