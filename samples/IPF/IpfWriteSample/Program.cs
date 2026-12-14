// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using DxFeed.Graal.Net.Ipf;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// A sample that writes instrument profiles to a file and reads them back, from the file and from a stream.
/// It needs no network.
/// </summary>
internal abstract class Program
{
    private const string DefaultFile = "profiles.ipf.zip";

    public static int Main(string[] args)
    {
        if (args.Length > 1 || (args.Length == 1 && args[0] == "--help"))
        {
            Console.WriteLine("usage: IpfWriteSample [<ipf-file>]");
            Console.WriteLine("where: <ipf-file> is name of the file to write; the format follows the name:");
            Console.WriteLine("                  *.zip, *.gz or plain text. The default is " + DefaultFile + ".");
            return args.Length > 1 ? 1 : 0;
        }

        var file = args.Length == 1 ? args[0] : DefaultFile;

        var stock = new InstrumentProfile
        {
            Type = "STOCK",
            Symbol = "TEST",
            Description = "Test stock",
            Currency = "USD",
        };
        stock.SetField("MYFIELD", "a custom field");

        var currency = new InstrumentProfile
        {
            Type = "CURRENCY",
            Symbol = "EUR/USD",
            Description = "Euro / US dollar",
        };

        var writer = new InstrumentProfileWriter();
        writer.WriteToFile(file, new[] { stock, currency });
        Console.WriteLine($"Written to {file}");

        Print("Read back from the file", new InstrumentProfileReader().ReadFromFile(file));

        // The same profiles through a stream: the writer compresses them as the name says, and the reader recognizes
        // the compression by the data.
        using var stream = new MemoryStream();
        writer.Write(stream, Path.GetFileName(file), new[] { stock, currency });
        stream.Position = 0;
        Print("Read back from a stream", new InstrumentProfileReader().Read(stream));

        return 0;
    }

    private static void Print(string title, List<InstrumentProfile> profiles)
    {
        Console.WriteLine($"{title}: {profiles.Count} profiles");
        foreach (var profile in profiles)
        {
            var names = new List<string>();
            profile.AddNonEmptyCustomFieldNames(names);
            var fields = string.Concat(names.ConvertAll(name => $" {name}={profile.GetField(name)}"));
            Console.WriteLine($"  {profile.Type} {profile.Symbol}{fields}");
        }
    }
}
