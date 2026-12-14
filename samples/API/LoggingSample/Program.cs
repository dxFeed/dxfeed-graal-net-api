// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// This sample shows how to receive the log of the library in a .NET callback and change its level at run time.
/// The callback here prints the entries; an application passes them to its own logging instead.
/// </summary>
internal abstract class Program
{
    private static void PrintUsage() =>
        Console.WriteLine(@"
Usage:
<address> <symbol> [<level>]

Where:
    address - The address to connect to (e.g. ""demo.dxfeed.com:7300"").
    symbol  - The symbol of the Quote events to subscribe to (e.g. ""AAPL"").
    level   - The level of the log: All, Trace, Debug, Info (default), Warn, Error or Off.

Example:
    demo.dxfeed.com:7300 AAPL Debug");

    public static void Main(string[] args)
    {
        if (args.Length < 2)
        {
            PrintUsage();
            return;
        }

        var address = args[0];
        var symbol = args[1];
        var level = args.Length > 2 ? Enum.Parse<LoggingLevel>(args[2], true) : LoggingLevel.Info;

        // Set the listener before the first use of the API, so that the messages of the start reach it too.
        // It is called on the thread that logs, maybe on several threads at once: it should be thread-safe and return
        // quickly.
        Logging.SetListener(entry => Console.WriteLine($"[log] {entry}"));
        Logging.SetLevel(level);

        using var endpoint = DXEndpoint.Create().Connect(address);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        subscription.AddEventListener(events =>
        {
            foreach (var e in events)
            {
                Console.WriteLine(e);
            }
        });
        subscription.AddSymbols(symbol);

        Thread.Sleep(TimeSpan.FromSeconds(5));

        // The level can be changed at any time.
        Console.WriteLine("Only warnings and errors from now on.");
        Logging.SetLevel(LoggingLevel.Warn);
        Thread.Sleep(TimeSpan.FromSeconds(5));
    }
}
