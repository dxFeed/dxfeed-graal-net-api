// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Prints the order book of a symbol that <see cref="OrderBookModel"/> builds: the composite, regional, aggregate and
/// individual orders chosen by a filter, with the lot size applied.
/// <p>Without <c>--address</c> the sample publishes a few orders to a local hub and prints the book with the filter
/// COMPOSITE and then with <c>--filter</c>, so it runs offline. With <c>--address</c> it prints the best orders of the
/// book on each change until Ctrl+C or the end of <c>--duration</c>.</p>
/// </summary>
internal abstract class Program
{
    private const string Usage = @"
Usage:
OrderBookModelSample [--address <address>] [--symbol <symbol>] [--filter <filter>] [--lot-size <n>]
                     [--depth <n>] [--duration <seconds>]

Where:
    --address  - The address to connect to (e.g. demo.dxfeed.com:7300); without it the sample publishes
                 a few orders to a local hub.
    --symbol   - The symbol of the book (BOOK-SAMPLE by default).
    --filter   - The filter: COMPOSITE, REGIONAL, AGGREGATE, ORDER, COMPOSITE_REGIONAL,
                 COMPOSITE_REGIONAL_AGGREGATE or ALL (the default).
    --lot-size - The lot size (1 by default).
    --depth    - How many orders of each side to print (10 by default).
    --duration - How long to run with --address, in seconds; 0, the default, runs until Ctrl+C.

Examples:
    OrderBookModelSample
    OrderBookModelSample --address demo.dxfeed.com:7300 --symbol AAPL --filter COMPOSITE_REGIONAL --depth 5";

    private static string? _address;
    private static string _symbol = "BOOK-SAMPLE";
    private static OrderBookModelFilter _filter = OrderBookModelFilter.All;
    private static int _lotSize = 1;
    private static int _depth = 10;
    private static int _duration;

    public static int Main(string[] args)
    {
        if (!ParseArguments(args))
        {
            Console.WriteLine(Usage);
            return 2;
        }

        try
        {
            using var model = new OrderBookModel();
            model.Filter = _filter;
            model.LotSize = _lotSize;
            model.Symbol = _symbol;
            if (_address == null)
            {
                RunOffline(model);
            }
            else
            {
                RunOnline(model, _address);
            }

            return 0;
        }
        catch (Exception e)
        {
            // The type only: the message of an error may contain the address.
            Console.Error.WriteLine($"The sample failed: {e.GetType().Name}");
            return 1;
        }
    }

    /// <summary>
    /// Prints the best orders of the book on each change until Ctrl+C or the end of the duration.
    /// </summary>
    private static void RunOnline(OrderBookModel model, string address)
    {
        using var stop = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Set();
        };

        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.Feed);

        // The handler runs on the thread of the model, so it reads the model there.
        model.ModelChanged += (_, _) => PrintBook(model);
        model.Attach(endpoint.GetFeed());
        endpoint.Connect(address);
        if (_duration > 0)
        {
            stop.Wait(TimeSpan.FromSeconds(_duration));
        }
        else
        {
            stop.Wait();
        }
    }

    /// <summary>
    /// Publishes individual orders on both sides and a composite buy order to a local hub, then prints the book with
    /// the filter COMPOSITE and with the filter of the arguments.
    /// </summary>
    private static void RunOffline(OrderBookModel model)
    {
        using var hub = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        var publisher = hub.GetPublisher();
        var filter = model.Filter;
        model.Filter = OrderBookModelFilter.Composite;
        model.Attach(hub.GetFeed());
        var orders = new[]
        {
            NewOrder(OrderSource.NTV, Scope.Order, Side.Buy, 1, 100, 10),
            NewOrder(OrderSource.NTV, Scope.Order, Side.Buy, 2, 101, 5),
            NewOrder(OrderSource.NTV, Scope.Order, Side.Sell, 3, 102, 7),
            NewOrder(OrderSource.DEFAULT, Scope.Composite, Side.Buy, 4, 99, 2),
        };
        PublishUntilNotEmpty(model, publisher, orders);
        PrintBook(model);

        // The model keeps the orders of all scopes: the filter only chooses the ones it shows.
        model.Filter = filter;
        PrintBook(model);
    }

    /// <summary>
    /// Publishes the orders until the book has an order, then once more: the orders published before the
    /// subscription of the model reaches the hub are lost, and the book shows only the orders that the filter
    /// chooses.
    /// </summary>
    private static void PublishUntilNotEmpty(OrderBookModel model, DXPublisher publisher, Order[] orders)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            publisher.PublishEvents(orders);
            Thread.Sleep(50);
            if (model.GetBuyOrders().Count + model.GetSellOrders().Count > 0)
            {
                // The model ignores the orders it already has, and gets the ones of a later subscription.
                publisher.PublishEvents(orders);
                Thread.Sleep(50);
                return;
            }

            if (stopwatch.Elapsed > TimeSpan.FromSeconds(10))
            {
                throw new TimeoutException("The orders did not arrive.");
            }
        }
    }

    private static Order NewOrder(OrderSource source, Scope scope, Side side, long index, double price, double size) =>
        new(_symbol)
        {
            // The index holds the source in its high bits: set the source after it.
            Index = index,
            EventSource = source,
            Scope = scope,
            OrderSide = side,
            Price = price,
            Size = size,
        };

    private static void PrintBook(OrderBookModel model)
    {
        var buy = model.GetBuyOrders();
        var sell = model.GetSellOrders();
        Console.WriteLine($"Filter {JavaName(model.Filter)}: {buy.Count} buy, {sell.Count} sell");
        PrintSide("Buy", buy);
        PrintSide("Sell", sell);
    }

    private static void PrintSide(string name, List<Order> orders)
    {
        foreach (var order in orders.Take(_depth))
        {
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "  {0} {1} x {2} ({3}, {4})",
                name,
                order.Price,
                order.Size,
                order.Scope,
                order.EventSource.Name));
        }
    }

    /// <summary>
    /// Returns the Java name of the filter, such as COMPOSITE_REGIONAL.
    /// </summary>
    private static string JavaName(OrderBookModelFilter filter)
    {
        var name = filter.ToString();
        var result = new StringBuilder();
        for (var i = 0; i < name.Length; ++i)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                result.Append('_');
            }

            result.Append(char.ToUpperInvariant(name[i]));
        }

        return result.ToString();
    }

    private static bool ParseArguments(string[] args)
    {
        for (var i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length)
            {
                return false;
            }

            var value = args[i + 1];
            switch (args[i])
            {
                case "--address":
                    _address = value;
                    break;
                case "--symbol":
                    _symbol = value;
                    break;
                case "--filter":
                    var filters = Enum.GetValues<OrderBookModelFilter>();
                    var filter = filters.Where(f => JavaName(f) == value).ToList();
                    if (filter.Count != 1)
                    {
                        return false;
                    }

                    _filter = filter[0];
                    break;
                case "--lot-size":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _lotSize) ||
                        _lotSize < 1)
                    {
                        return false;
                    }

                    break;
                case "--depth":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _depth))
                    {
                        return false;
                    }

                    break;
                case "--duration":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _duration))
                    {
                        return false;
                    }

                    break;
                default:
                    return false;
            }
        }

        return true;
    }
}
