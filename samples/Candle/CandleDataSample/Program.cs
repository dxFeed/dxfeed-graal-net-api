// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Demonstrates how to download the history of candles and time and sales from the candle web service
/// with <see cref="HistoryEndpoint"/>, without a feed connection.
/// For more details about the service see
/// <a href="https://kb.dxfeed.com/en/data-services/aggregated-data-services/candlewebservice.html">KB</a>.
/// </summary>
internal abstract class Program
{
    private static void WriteHelp() =>
        Console.WriteLine(
            "Usage: <address> <user> <password> <baseSymbol> <fromTime> <toTime>\n" +
            "where\n" +
            "    address    - The address of the candle web service, for example:\n" +
            "                     https://tools-demo.dxfeed.com/candledata-preview\n" +
            "                     https://tools.dxfeed.com/candledata\n" +
            "    user       - The user name.\n" +
            "    password   - The password.\n" +
            "    baseSymbol - The symbol of the time and sales; the candles are hourly ones of it ({=h}),\n" +
            "                 for example IBM, AAPL, MSFT.\n" +
            "    fromTime   - The start of the time range, for example 20261207-100000,\n" +
            "                 2026-12-07T15:00:00Z or a number of milliseconds since the Unix epoch.\n" +
            "    toTime     - The end of the time range, in the same formats.\n" +
            "                 The service keeps a limited depth of history. It reads the range in its own\n" +
            "                 time zone, while the range is sent in the local time zone of this process.\n" +
            "example:\n" +
            "    https://tools-demo.dxfeed.com/candledata-preview demo demo IBM 20261207-100000 20261207-120000\n");

    private static async Task<int> Main(string[] args)
    {
        if (args.Length < 6)
        {
            WriteHelp();
            return 0;
        }

        var address = args[0];
        var user = args[1];
        var password = args[2];
        var baseSymbol = args[3];
        var from = TimeFormat.Default.Parse(args[4]);
        var to = TimeFormat.Default.Parse(args[5]);

        try
        {
            // The endpoint keeps the credentials and never shows them: neither in ToString nor in exception texts.
            using var endpoint = HistoryEndpoint.NewBuilder()
                .WithAddress(address)
                .WithUserName(user)
                .WithPassword(password)
                .Build();

            // A blocking request: the hourly candles of the symbol.
            var candleSymbol = CandleSymbol.ValueOf(baseSymbol, CandlePeriod.ValueOf(1, CandleType.Hour));
            var candles = endpoint.GetTimeSeries<Candle>(candleSymbol, from, to);
            Print("candles", candles);

            // A request that does not block the thread; the token stops waiting for it after a minute.
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            var timeAndSales = await endpoint.GetTimeSeriesAsync<TimeAndSale>(baseSymbol, from, to, timeout.Token);
            Print("time and sales", timeAndSales);
            return 0;
        }
        catch (JavaException e)
        {
            // The text of the exception hides the credentials.
            Console.Error.WriteLine($"The request failed: {e.Message}");
            return 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("The request did not complete in time.");
            return 1;
        }
    }

    private static void Print<TE>(string name, IList<TE> events)
        where TE : IEventType
    {
        Console.WriteLine($"Received {name}: {events.Count}");
        if (events.Count > 0)
        {
            Console.WriteLine($"    first: {events[0]}");
            Console.WriteLine($"    last:  {events.Last()}");
        }
    }
}
