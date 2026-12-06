// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Keeps the daily candles of the last month and the orders of one source for a symbol in the list models
/// <see cref="TimeSeriesEventModel{TE}"/> and <see cref="IndexedEventModel{TE}"/>, and prints the lists as they change.
/// </summary>
internal abstract class Program
{
    public static async Task Main(string[] args)
    {
        var symbol = args.Length > 0 ? args[0] : "AAPL";
        var feed = DXFeed.GetInstance();

        // The daily candles of the last 30 days, ordered by time.
        using var candles = new TimeSeriesEventModel<Candle>(feed);
        candles.EventsChanged += (_, e) =>
        {
            if (e.Events.Count > 0)
            {
                var last = e.Events[e.Events.Count - 1];
                Console.WriteLine($"{e.Events.Count} daily candles, the last one: {last}");
            }
        };
        candles.Symbol = CandleSymbol.ValueOf(symbol, CandlePeriod.Day);
        candles.FromTime = DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeMilliseconds();

        // The orders of the NTV source, ordered by index; at most 100 are kept.
        using var orders = new IndexedEventModel<Order>(feed) { SizeLimit = 100 };
        orders.EventsChanged += (_, e) => Console.WriteLine($"{e.Events.Count} orders of {symbol} from NTV");
        orders.Source = OrderSource.NTV;
        orders.Symbol = symbol;

        Console.WriteLine($"Subscribed to the candles and orders of {symbol}. Press Ctrl+C to exit.");
        await Task.Delay(Timeout.Infinite);
    }
}
