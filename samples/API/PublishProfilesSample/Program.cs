// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Linq;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Starts a publisher on the address (for example <c>:7700</c> to accept connections on port 7700) and, whenever a
/// client subscribes to the <see cref="Profile"/> of a symbol that ends with <c>:TEST</c>, publishes a profile with
/// the description <c>Test symbol</c> for it.
/// <br/>
/// Usage: <c>PublishProfilesSample &lt;address&gt;</c>.
/// The sample never prints the address: it may carry a token.
/// </summary>
internal abstract class Program
{
    public static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine(@"
Usage:
<address>

Where:
    address - The address to publish on (e.g. :7700 to accept connections on port 7700).

Then subscribe to the Profile of a symbol that ends with :TEST, for example:
    Tools Connect localhost:7700 Profile AAPL:TEST");
            return 0;
        }

        var address = args[0];

        try
        {
            // Inside the try: a wrong address fails here, and its message may contain the address.
            using var endpoint = DXEndpoint.Create(DXEndpoint.Role.Publisher).Connect(address);
            var publisher = endpoint.GetPublisher();

            // The handler first receives the symbols already subscribed, then every symbol subscribed later.
            publisher.GetSubscription(typeof(Profile)).SymbolsAdded += (_, e) =>
            {
                var profiles = e.Symbols
                    .OfType<string>()
                    .Where(symbol => symbol.EndsWith(":TEST", StringComparison.Ordinal))
                    .Select(symbol => new Profile(symbol) { Description = "Test symbol" })
                    .ToArray();
                if (profiles.Length > 0)
                {
                    publisher.PublishEvents(profiles);
                }
            };

            Console.WriteLine("Publishing profiles of the *:TEST symbols. Press Enter to stop.");
            Console.ReadLine();
            return 0;
        }
        catch (Exception e)
        {
            // The type only: the message of an error may contain the address.
            Console.Error.WriteLine($"The publisher failed: {e.GetType().Name}");
            return 1;
        }
    }
}
