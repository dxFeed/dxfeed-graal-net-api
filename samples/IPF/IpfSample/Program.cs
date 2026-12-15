// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// An sample that demonstrates a subscription using InstrumentProfile.
/// Use default DXFeed instance for that data feed address is defined by "dxfeed.system.properties" file.
/// The properties file is copied to the build output directory from the project directory.
/// </summary>
internal abstract partial class Program
{
    public static async Task Main(string[] args)
    {
        if (args.Length < 2)
        {
            var eventTypeNames = ReflectionUtil.CreateTypesString(DXEndpoint.GetEventTypes());
            Console.WriteLine("usage: DXFeedIpfConnect <type> <ipf-file> [token]");
            Console.WriteLine("where: <type>     is dxfeed event type (" + eventTypeNames + ")");
            Console.WriteLine("       <ipf-file> is name of instrument profiles file");
            Console.WriteLine("       [token]    is authorization token, e.g 'Bearer <token>'");

            return;
        }

        var type = args[0];
        var ipfFile = args[1];
        var token = args.Length > 2 ? AuthToken.ValueOf(args[2]) : null;

        var eventType = CmdArgsUtil.ParseTypes(type);
        var sub = DXFeed.GetInstance().CreateSubscription(eventType);
        // Listener must be attached before symbols are added.
        sub.AddEventListener(events =>
        {
            // Prints all received events.
            foreach (var quote in events)
            {
                Console.WriteLine(quote);
            }
        });

        // Adds specified symbol.
        sub.AddSymbols(GetSymbols(ipfFile, token));

        await Task.Delay(Timeout.Infinite);
    }

    private static List<string> GetSymbols(string filename, AuthToken? token)
    {
        Console.WriteLine($"Reading instruments from {HideUserInfo(filename)}");
        var profiles = new InstrumentProfileReader().ReadFromFile(filename, token);
        // This is just a sample, any arbitrary filtering may go here.
        var filter = (InstrumentProfile profile) =>
            profile.Type.Equals("STOCK", StringComparison.Ordinal); // stocks
        var result = new List<string>();
        Console.WriteLine("Selected symbols are:");
        foreach (var profile in profiles.Where(profile => filter(profile)))
        {
            result.Add(profile.Symbol);
            Console.WriteLine($"{profile.Symbol} ({profile.Description})");
        }

        return result;
    }

    // An IPF address may carry a user and a password ("https://user:password@host/profiles.ipf.zip"):
    // prints the address with them hidden.
    private static string HideUserInfo(string address) =>
        UserInfoRegex().Replace(address, "$1****@");

    // The user information goes from "://" to the last "@" before the path.
    [GeneratedRegex(@"(://)[^/\[\]\s]+@")]
    private static partial Regex UserInfoRegex();
}
