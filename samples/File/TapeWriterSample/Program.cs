// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Linq;
using DxFeed.Graal.Net.Tape;

namespace DxFeed.Graal.Net.Samples;

/// <summary>
/// Writes quotes to a tape file with the tape writer of the Graal Native SDK: QD records written by native code,
/// without an endpoint. The default address is <c>TapeWriter.out.txt[format=text]</c>; <c>[format=binary]</c> writes a
/// binary tape. The tape reads back as any QD tape, for example with the ConvertTapeFileSample.
/// </summary>
internal abstract class Program
{
    public static int Main(string[] args)
    {
        var address = args.Length > 0 ? args[0] : "TapeWriter.out.txt[format=text]";
        if (!TapeWriter.IsAvailable)
        {
            Console.Error.WriteLine("The Graal Native SDK library has no tape writer.");
            return 1;
        }

        Console.WriteLine($"Writing the {TapeWriter.QdVersion} scheme to {address}");

        // The records and the fields are those of QD: Quote, its BidPrice, AskPrice and so on.
        var quote = TapeRecord.Find("Quote");
        using var writer = TapeWriter.Open(address);

        // The numbers of the fields depend on the writer: with time=field, the default of text tapes, the fields
        // EventTime and EventSequence come first.
        var fields = writer.FindFields(quote, "BidPrice", "BidSize", "AskPrice", "AskSize");
        var time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // A record at a time: WriteRecord begins it, sets its fields and ends it, and does not write it when a setter
        // fails. A field that is not set is 0.
        foreach (var (symbol, bid, ask) in new[] { ("TEST1", 10.1, 10.2), ("TEST2", 17.1, 17.2) })
        {
            writer.WriteRecord(
                quote,
                symbol,
                w =>
                {
                    w.SetDouble(fields[0], bid);
                    w.SetDouble(fields[1], 100);
                    w.SetDouble(fields[2], ask);
                    w.SetDouble(fields[3], 200);
                },
                timeMillis: time);
        }

        // The end of a batch, as the end of one PublishEvents call in QD.
        writer.EndBatch();

        // Or a batch of records: the values of the fields of the writer from 0, the raw WideDecimal of QD for the
        // prices (an integer n is n << 8 | 128).
        var values = new TapeValue[fields.Max() + 1];
        values[fields[0]] = TapeValue.FromNumber((20 << 8) | 128);
        values[fields[2]] = TapeValue.FromNumber((21 << 8) | 128);
        writer.WriteBatch(new[] { new TapeBatchRecord(quote, "TEST3", values, timeMillis: time) });

        // Close the writer: a failed write of the file throws here.
        writer.Close();
        Console.WriteLine("Done.");
        return 0;
    }
}
