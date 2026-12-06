// <copyright file="NuamOrder.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Events.Custom;

/// <summary>
/// Represents an extension of <see cref="Order"/> for the symbols traded on the Nuam Exchange.
/// It is the new Regional Holding that integrates the Santiago, Lima, and Colombia Stock Exchanges into a single market.
/// <br/>
/// It includes the Nuam Exchange internal data, obtained directly from the matching engine, such as additional
/// internal ids, customer additional info, extended matching options, info about triggers, the structure of quantity,
/// etc., see properties for details.
/// <br/>
/// The Nuam flags are mapped to the <see cref="OrderType"/> and <see cref="TimeInForce"/> properties.
/// <br/>
/// The order sources that publish it are those for which <see cref="OrderSource.IsPublishable"/> of
/// <c>typeof(NuamOrder)</c> is <c>true</c>: <see cref="OrderSource.NUAM"/> and <see cref="OrderSource.nuam"/>.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/custom/NuamOrder.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.NuamOrder)]
public class NuamOrder : Order
{
    /*
     * Nuam flags property has several significant bits that are packed into an integer in the following way:
     *   31..8            7..4              3..0
     * +--------+---------------------+------------+
     * |        | Time In Force Type  | Order Type |
     * +--------+---------------------+------------+
     */

    // NUAM_ORDER_TYPE values are taken from NuamOrderType enum.
    private const int NuamOrderTypeMask = 15;
    private const int NuamOrderTypeShift = 0;

    // NUAM_TIME_IN_FORCE_TYPE values are taken from NuamTimeInForceType enum.
    private const int NuamTimeInForceTypeMask = 15;
    private const int NuamTimeInForceTypeShift = 4;

    /// <summary>
    /// Initializes a new instance of the <see cref="NuamOrder"/> class.
    /// </summary>
    public NuamOrder()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NuamOrder"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public NuamOrder(string? eventSymbol)
        : base(eventSymbol)
    {
    }

    /// <summary>
    /// Gets or sets the actor owning the order, which is the actor entering the order initially or the appointed owner
    /// in the case the order was entered on behalf of someone else.
    /// The owning actor never changes during the order's lifetime.
    /// </summary>
    public int ActorId { get; set; }

    /// <summary>
    /// Gets or sets the participant owning the order.
    /// </summary>
    public int ParticipantId { get; set; }

    /// <summary>
    /// Gets or sets the actor submitting the message that changed the order. This can be the same as
    /// <see cref="ActorId"/> if entering order on own account or the same as <see cref="OnBehalfOfSubmitterId"/>
    /// if not entered by the owner. The submitter ID is the last one that entered a message operating on the order.
    /// </summary>
    public int SubmitterId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of an actor submitting an order message on behalf of someone else.
    /// When first set, it never changes.
    /// </summary>
    public int OnBehalfOfSubmitterId { get; set; }

    /// <summary>
    /// Gets or sets a client generated order identity, referred to as ClOrdID in FIX protocol.
    /// </summary>
    public string? ClientOrderId { get; set; }

    /// <summary>
    /// Gets or sets the account to use for this order (called exClient in the external API).
    /// </summary>
    public string? CustomerAccount { get; set; }

    /// <summary>
    /// Gets or sets a free text field filled in by the client entering the transaction.
    /// </summary>
    public string? CustomerInfo { get; set; }

    /// <summary>
    /// Gets or sets exchange-specific information that can be included with an order.
    /// It may contain unprintable characters.
    /// </summary>
    public string? ExchangeInfo { get; set; }

    /// <summary>
    /// Gets or sets the type of the validity period for the order, that is, the amount of time
    /// an order will remain in the order book if not fully matched.
    /// </summary>
    public NuamTimeInForceType TimeInForce
    {
        get => NuamTimeInForceTypeExt.ValueOf(BitUtil.GetBits(NuamFlags, NuamTimeInForceTypeMask, NuamTimeInForceTypeShift));
        set => NuamFlags = BitUtil.SetBits(NuamFlags, NuamTimeInForceTypeMask, NuamTimeInForceTypeShift, (int)value);
    }

    /// <summary>
    /// Gets or sets additional information required to define the validity period of the order.
    /// Its interpretation depends on the <see cref="TimeInForce"/> type:
    /// for <see cref="NuamTimeInForceType.GoodTilSession"/> it is the Session Type Number for the session
    /// after which the order will expire;
    /// for <see cref="NuamTimeInForceType.NumberOfDays"/> it is the number of days after which the order will expire.
    /// </summary>
    public int TimeInForceData { get; set; }

    /// <summary>
    /// Gets or sets the order book ID the order will trigger on. Only applicable for trigger on price orders.
    /// For example, it is possible to enter a trigger order that triggers on prices from one order book,
    /// triggerOrderBookId, but when it is triggered it will be stored in another order book, orderBookId.
    /// For example, you may want to trigger on prices in the most liquid future order book (the closest expiration),
    /// but want to match in another future order book.
    /// </summary>
    public int TriggerOrderBookId { get; set; }

    /// <summary>
    /// Gets or sets the trigger price of this Nuam order.
    /// </summary>
    public double TriggerPrice { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the trigger session type, which is used to specify which session type to trigger on.
    /// </summary>
    public int TriggerSessionType { get; set; }

    /// <summary>
    /// Gets or sets the type of the order.
    /// </summary>
    public NuamOrderType OrderType
    {
        get => NuamOrderTypeExt.ValueOf(BitUtil.GetBits(NuamFlags, NuamOrderTypeMask, NuamOrderTypeShift));
        set => NuamFlags = BitUtil.SetBits(NuamFlags, NuamOrderTypeMask, NuamOrderTypeShift, (int)value);
    }

    /// <summary>
    /// Gets or sets the actual full order quantity.
    /// The order quantity is not changed when an order is matched.
    /// </summary>
    public double OrderQuantity { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the actual display quantity of a reserve order at the end of the transaction.
    /// It is <see cref="double.NaN"/> if this is not a reserve order.
    /// </summary>
    public double DisplayQuantity { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the initial display quantity of a reserve order.
    /// It is <see cref="double.NaN"/> if this is not a reserve order.
    /// </summary>
    public double RefreshQuantity { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the remaining (open) quantity of the order.
    /// </summary>
    public double LeavesQuantity { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the matched quantity within the transaction resulting in the order being updated.
    /// </summary>
    public double MatchedQuantity { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the implementation-specific flags relevant only for the Nuam Exchange:
    /// the <see cref="OrderType"/> and the <see cref="TimeInForce"/>.
    /// </summary>
    internal int NuamFlags { get; set; }

    /// <summary>
    /// Returns string representation of this Nuam order event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "NuamOrder{" + BaseFieldsToString() +
        ", marketMaker='" + StringUtil.EncodeNullableString(MarketMaker) + "'" +
        ", actorId=" + ActorId.ToString(CultureInfo.InvariantCulture) +
        ", participantId=" + ParticipantId.ToString(CultureInfo.InvariantCulture) +
        ", submitterId=" + SubmitterId.ToString(CultureInfo.InvariantCulture) +
        ", onBehalfOfSubmitterId=" + OnBehalfOfSubmitterId.ToString(CultureInfo.InvariantCulture) +
        ", clientOrderId='" + StringUtil.EncodeNullableString(ClientOrderId) + "'" +
        ", customerAccount='" + StringUtil.EncodeNullableString(CustomerAccount) + "'" +
        ", customerInfo='" + StringUtil.EncodeNullableString(CustomerInfo) + "'" +
        ", timeInForce=" + TimeInForce +
        ", timeInForceData=" + TimeInForceData.ToString(CultureInfo.InvariantCulture) +
        ", triggerOrderBookId=" + TriggerOrderBookId.ToString(CultureInfo.InvariantCulture) +
        ", triggerPrice=" + TriggerPrice.ToString(CultureInfo.InvariantCulture) +
        ", triggerSessionType=" + TriggerSessionType.ToString(CultureInfo.InvariantCulture) +
        ", orderType=" + OrderType +
        ", orderQuantity=" + OrderQuantity.ToString(CultureInfo.InvariantCulture) +
        ", displayQuantity=" + DisplayQuantity.ToString(CultureInfo.InvariantCulture) +
        ", refreshQuantity=" + RefreshQuantity.ToString(CultureInfo.InvariantCulture) +
        ", leavesQuantity=" + LeavesQuantity.ToString(CultureInfo.InvariantCulture) +
        ", matchedQuantity=" + MatchedQuantity.ToString(CultureInfo.InvariantCulture) +
        "}";
}
