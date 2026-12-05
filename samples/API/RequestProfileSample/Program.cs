// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Connects to the address (for example <c>demo.dxfeed.com:7300</c>, or <c>localhost:7700</c> of a running publisher),
/// requests the <see cref="Profile"/> of the symbol, prints it, and exits.
/// <br/>
/// Usage: <c>RequestProfileSample &lt;address&gt; &lt;symbol&gt;</c>.
/// The sample never prints the address: it may carry a token.
/// </summary>
internal abstract class Program
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static async Task<int> Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine(@"
Usage:
<address> <symbol>

Where:
    address - The address to connect to (e.g. demo.dxfeed.com:7300 or localhost:7700).
    symbol  - The symbol to request the profile of (e.g. AAPL, IBM).");
            return 0;
        }

        var address = args[0];
        var symbol = args[1];

        try
        {
            // Inside the try: a wrong address fails here, and its message may contain the address.
            using var endpoint = DXEndpoint.Create(DXEndpoint.Role.Feed).Connect(address);
            using var timeout = new CancellationTokenSource(Timeout);
            var profile = await endpoint.GetFeed().GetLastEventAsync<Profile>(symbol, timeout.Token);
            Console.WriteLine(profile);
            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine($"No profile of {symbol} within {Timeout.TotalSeconds} seconds");
            return 1;
        }
        catch (Exception e)
        {
            // The type only: the message of an error may contain the address.
            Console.Error.WriteLine($"The request failed: {e.GetType().Name}");
            return 1;
        }
    }
}
