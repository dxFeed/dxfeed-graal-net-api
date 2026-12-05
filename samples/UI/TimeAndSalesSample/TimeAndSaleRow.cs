// <copyright file="TimeAndSaleRow.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Utils;

namespace TimeAndSalesSample;

/// <summary>
/// A copy of the fields of a <see cref="TimeAndSale"/> that the table shows. The listener of the model copies the
/// events into rows before it passes them to the UI thread, so the UI never touches the events of the feed.
/// </summary>
public sealed class TimeAndSaleRow
{
    private static readonly TimeFormat TimeFormat = TimeFormat.Default.WithMillis();

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeAndSaleRow"/> class from the event.
    /// </summary>
    /// <param name="e">The event.</param>
    public TimeAndSaleRow(TimeAndSale e)
    {
        TimeMillis = e.Time;
        IndexValue = e.Index;
        IsRemove = EventFlags.IsRemove(e);
        Time = TimeFormat.Format(e.Time);
        Index = e.Index.ToString(CultureInfo.InvariantCulture);
        ExchangeCode = e.ExchangeCode == '\0' ? string.Empty : e.ExchangeCode.ToString();
        Price = Format(e.Price);
        Size = Format(e.Size);
        BidPrice = Format(e.BidPrice);
        AskPrice = Format(e.AskPrice);
        SaleConditions = e.ExchangeSaleConditions ?? string.Empty;
    }

    /// <summary>Gets the time of the trade in milliseconds since the Unix epoch.</summary>
    public long TimeMillis { get; }

    /// <summary>Gets the index of the event: a later event with the same index replaces or removes this one.</summary>
    public long IndexValue { get; }

    /// <summary>Gets a value indicating whether the event removes the row with the same index.</summary>
    public bool IsRemove { get; }

    /// <summary>Gets the time of the trade.</summary>
    public string Time { get; }

    /// <summary>Gets the index of the event.</summary>
    public string Index { get; }

    /// <summary>Gets the exchange code.</summary>
    public string ExchangeCode { get; }

    /// <summary>Gets the price of the trade.</summary>
    public string Price { get; }

    /// <summary>Gets the size of the trade.</summary>
    public string Size { get; }

    /// <summary>Gets the bid price at the time of the trade.</summary>
    public string BidPrice { get; }

    /// <summary>Gets the ask price at the time of the trade.</summary>
    public string AskPrice { get; }

    /// <summary>Gets the sale conditions of the exchange.</summary>
    public string SaleConditions { get; }

    private static string Format(double value) =>
        double.IsNaN(value) ? string.Empty : value.ToString(CultureInfo.InvariantCulture);
}
