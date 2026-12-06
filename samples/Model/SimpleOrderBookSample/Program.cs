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
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Builds an order book of a symbol and an order source with <see cref="IndexedTxModel{TE}"/> and prints its top
/// levels with the scope of each order every second. Without an address it uses the default <see cref="DXFeed"/>
/// instance, whose data feed address is defined by the <c>dxfeed.system.properties</c> file. The properties file is
/// copied to the build output directory from the samples directory.
/// <br/>
/// The sample never prints the address: it may carry a token.
/// </summary>
internal abstract class Program
{
    private const int DepthLimit = 5;

    private const string Usage = @"
Usage:
SimpleOrderBookSample <symbol> <source> [<address>] [scope=<scope>] [--duration <seconds>]

Where:
    symbol   - The security symbol to get events for (e.g. ""AAPL"").
    source   - The order source (e.g. ""NTV"").
    address  - The address to connect to (e.g. ""demo.dxfeed.com:7300""). The default is the address of the
               ""dxfeed.system.properties"" file.
    scope    - Shows only the orders of the scope: ""composite"", ""regional"", ""aggregate"" or ""order"".
    duration - Run for the given number of seconds and exit: the exit code is 0 if the book had orders, 1 otherwise.
               Without it the sample runs until it is stopped (Ctrl+C).

Examples:
    SimpleOrderBookSample AAPL NTV
    SimpleOrderBookSample AAPL NTV demo.dxfeed.com:7300 scope=aggregate --duration 10";

    public static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine(Usage);
            return 0;
        }

        try
        {
            return Run(args);
        }
        catch (Exception e)
        {
            // The type only: the message of an error may contain the address.
            Console.Error.WriteLine($"The sample failed: {e.GetType().Name}");
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        var symbol = args[0];
        OrderSource source;
        try
        {
            source = OrderSource.ValueOf(args[1]);
        }
        catch (ArgumentException)
        {
            // No argument values in the messages: a misplaced argument may be an address with a token.
            return Fail("Invalid source (argument #2)");
        }

        string? address = null;
        Scope? scope = null;
        TimeSpan? duration = null;

        for (var i = 2; i < args.Length; i++)
        {
            var arg = args[i];

            if (arg == "--duration")
            {
                if (i + 1 == args.Length)
                {
                    return Fail("No value of --duration");
                }

                if (!double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ||
                    !double.IsFinite(seconds) || seconds < 0)
                {
                    return Fail("Invalid value of --duration");
                }

                duration = TimeSpan.FromSeconds(seconds);
            }
            else if (arg.StartsWith("scope=", StringComparison.Ordinal))
            {
                scope = FindScope(arg.Substring(6));

                if (scope == null)
                {
                    return Fail("Unknown scope");
                }
            }
            else if (address == null)
            {
                address = arg;
            }
            else
            {
                // The position only: the argument may be an address with a token.
                return Fail($"Unexpected argument #{i + 1}");
            }
        }

        var book = new OrderBook(scope);

        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        // Without an address the endpoint address to use is stored in the "dxfeed.system.properties" file.
        var endpoint = address == null ? null : DXEndpoint.Create();
        bool hadOrders;

        try
        {
            endpoint?.Connect(address!);
            var feed = endpoint?.GetFeed() ?? DXFeed.GetInstance();

            using var model = IndexedTxModel<Order>.NewBuilder()
                .WithFeed(feed)
                .WithSymbol(symbol)
                .WithSources(source)
                .WithListener((_, events, isSnapshot) => book.Update(events, isSnapshot))
                .Build();

            hadOrders = false;
            var stopwatch = Stopwatch.StartNew();

            while (duration == null || stopwatch.Elapsed < duration)
            {
                if (stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(1)))
                {
                    break;
                }

                // Prints an order book every second; the last read is after the last second of the run.
                var (buyOrders, sellOrders) = book.GetBook();

                hadOrders = hadOrders || buyOrders.Count > 0 || sellOrders.Count > 0;
                PrintBook(buyOrders, sellOrders);
            }
        }
        finally
        {
            endpoint?.CloseAndAwaitTermination();
        }

        if (!hadOrders)
        {
            Console.WriteLine("No orders");
        }

        return hadOrders ? 0 : 1;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        Console.WriteLine(Usage);
        return 1;
    }

    // Finds a scope by its name, ignoring the case: "order" is Scope.Order.
    private static Scope? FindScope(string name) =>
        Enum.GetValues<Scope>()
            .Cast<Scope?>()
            .FirstOrDefault(scope => string.Equals(scope.ToString(), name, StringComparison.OrdinalIgnoreCase));

    private static void PrintBook(List<Order> buyOrders, List<Order> sellOrders)
    {
        if (buyOrders.Count == 0 && sellOrders.Count == 0)
        {
            return;
        }

        var limit = Math.Min(Math.Max(buyOrders.Count, sellOrders.Count), DepthLimit);

        for (var i = 0; i < limit; i++)
        {
            Console.WriteLine($"{GetOrderInfo(buyOrders, i, Side.Buy)}\t{GetOrderInfo(sellOrders, i, Side.Sell)}");
        }

        Console.WriteLine();
    }

    private static string GetOrderInfo(List<Order> orders, int i, Side side)
    {
        // The names in upper case, as in the other dxFeed Graal APIs: BUY, SELL, COMPOSITE, ORDER.
        var sideName = side.ToString().ToUpperInvariant();

        if (i >= orders.Count)
        {
            return $"{sideName} [None]";
        }

        var order = orders[i];

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{sideName} [Source: {order.EventSource}, Scope: {order.Scope.ToString().ToUpperInvariant()}, " +
            $"Size: {order.Size,8:F4}, Price: {order.Price,8:F2}]");
    }

    /// <summary>
    /// The orders of one source by their index, and the buy and sell sides of the book.
    /// The listener of the model updates it, the main thread reads it.
    /// </summary>
    private sealed class OrderBook
    {
        // The price in descending order, the index if the prices are equal.
        private static readonly IComparer<Order> BuyComparer = Comparer<Order>.Create((a, b) =>
        {
            var byPrice = b.Price.CompareTo(a.Price);
            return byPrice != 0 ? byPrice : a.Index.CompareTo(b.Index);
        });

        // The price in ascending order, the index if the prices are equal.
        private static readonly IComparer<Order> SellComparer = Comparer<Order>.Create((a, b) =>
        {
            var byPrice = a.Price.CompareTo(b.Price);
            return byPrice != 0 ? byPrice : a.Index.CompareTo(b.Index);
        });

        private readonly Scope? _scope; // Shows only the orders of this scope, all the orders if null.
        private readonly object _lock = new();
        private readonly Dictionary<long, Order> _ordersByIndex = new();
        private readonly SortedSet<Order> _buyOrders = new(BuyComparer);
        private readonly SortedSet<Order> _sellOrders = new(SellComparer);

        public OrderBook(Scope? scope) =>
            _scope = scope;

        public void Update(IEnumerable<Order> events, bool isSnapshot)
        {
            lock (_lock)
            {
                if (isSnapshot)
                {
                    // If this is a snapshot, clear the order book.
                    _ordersByIndex.Clear();
                    _buyOrders.Clear();
                    _sellOrders.Clear();
                }

                foreach (var order in events)
                {
                    // Remove the old order if it exists.
                    if (_ordersByIndex.Remove(order.Index, out var old))
                    {
                        SideOf(old).Remove(old);
                    }

                    if (EventFlags.IsRemove(order))
                    {
                        // Skip removed events.
                        continue;
                    }

                    _ordersByIndex[order.Index] = order;

                    // Add the order to the appropriate side if needed.
                    if (order.HasSize && (_scope == null || order.Scope == _scope))
                    {
                        SideOf(order).Add(order);
                    }
                }
            }
        }

        public (List<Order> BuyOrders, List<Order> SellOrders) GetBook()
        {
            lock (_lock)
            {
                return (_buyOrders.ToList(), _sellOrders.ToList());
            }
        }

        private SortedSet<Order> SideOf(Order order) =>
            order.OrderSide == Side.Buy ? _buyOrders : _sellOrders;
    }
}
