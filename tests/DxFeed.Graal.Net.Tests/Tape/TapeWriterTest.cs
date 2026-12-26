// <copyright file="TapeWriterTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Tape;
using DxFeed.Graal.Net.Tape;

namespace DxFeed.Graal.Net.Tests.Tape;

/// <summary>
/// The tape writer of the SDK: the scheme, the content of a text tape, the bytes of QD, tapes that read back with the
/// same events, and the errors.
/// </summary>
[TestFixture]
public class TapeWriterTest
{
    private readonly string _run = Guid.NewGuid().ToString("N");
    private readonly List<string> _files = new();

    [TearDown]
    public void DeleteFiles()
    {
        foreach (var file in _files)
        {
            File.Delete(file);
        }

        _files.Clear();
    }

    [Test]
    public void TheSchemeListsTheRecordsAndFieldsOfQd()
    {
        var quote = TapeRecord.Find("Quote");
        var fields = quote.Fields.Select(field => (field.Name, field.SerialType)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(TapeWriter.IsAvailable, Is.True);
            Assert.That(TapeWriter.QdVersion, Does.StartWith("QDS-"));
            Assert.That(quote.Name, Is.EqualTo("Quote"));
            Assert.That(quote.ToString(), Is.EqualTo("Quote"));
            Assert.That(fields, Does.Contain(("BidPrice", TapeSerialType.WideDecimal)));
            Assert.That(fields, Does.Contain(("BidTime", TapeSerialType.TimeSeconds)));
            Assert.That(fields, Does.Contain(("BidExchangeCode", TapeSerialType.UtfChar)));
            Assert.That(quote.Fields.Select(field => field.Index), Is.EqualTo(Enumerable.Range(0, fields.Count)));
            Assert.That(TapeRecord.TryFind("Quote&Q", out _), Is.True);

            // The field of Message is a serialized Java object.
            Assert.That(
                TapeRecord.Find("Message").Fields.Select(field => (field.Name, field.SerialType)),
                Is.EqualTo(new[] { ("Message", TapeSerialType.SerialObject) }));
            Assert.That(TapeRecord.TryFind("NoSuchRecord", out _), Is.False);
            Assert.That(TapeRecord.TryFind("Qu\0ote", out _), Is.False);

            var all = TapeRecord.All;
            Assert.That(all, Does.Contain(quote).And.Contain(TapeRecord.Find("Trade")));
            Assert.That(all.Select(record => record.Index), Is.EqualTo(Enumerable.Range(0, all.Count)));
        });
    }

    [Test]
    public void AnUnknownRecordIsATapeException()
    {
        var e = Assert.Throws<TapeException>(() => TapeRecord.Find("NoSuchRecord"));
        Assert.Multiple(() =>
        {
            Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.InvalidArgument));
            Assert.That(e.Message, Does.Contain("NoSuchRecord"));
            Assert.That(e.RecordErrors, Is.Empty);
        });
        Assert.Throws<ArgumentNullException>(() => TapeRecord.Find(null!));
    }

    [Test]
    public void AnOldLibraryGivesNotSupportedBeforeTheNativeCall()
    {
        var old = new FeatureNative(_ => false);
        var otherRevision = new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision + 1);
        Assert.Multiple(() =>
        {
            var e = Assert.Throws<NotSupportedException>(() => TapeWriter.Open(TempFile("old.qds"), old));
            Assert.That(e!.Message, Does.Contain(FeatureNative.TapeWriter).And.Contain("3.21.0"));
            Assert.Throws<NotSupportedException>(() => TapeRecord.TryFind("Quote", out _, old));
            Assert.Throws<NotSupportedException>(() => TapeRecord.GetAll(old));
            Assert.Throws<NotSupportedException>(() => TapeWriter.Open(TempFile("old.qds"), otherRevision));
            Assert.That(TapeNative.IsAvailable(old), Is.False);
            Assert.That(TapeNative.IsAvailable(otherRevision), Is.False);
        });
    }

    [Test]
    public void ALibraryWithTheFeatureButWithoutTheFunctionsGivesNotSupported()
    {
        // SDK 3.20.0: the same feature and advanced revision, but only the dxfg_v4_tape_ functions.
        var features = new FeatureNative(_ => true);
        Func<bool> noFunctions = () => throw new EntryPointNotFoundException();
        Assert.Multiple(() =>
        {
            var e = Assert.Throws<NotSupportedException>(() => TapeNative.Require(features, noFunctions));
            Assert.That(e!.Message, Does.Contain(FeatureNative.TapeWriter).And.Contain("3.21.0"));
            Assert.Throws<NotSupportedException>(() => TapeNative.Require(features, () => false));
            Assert.DoesNotThrow(() => TapeNative.Require(features, () => true));
            Assert.That(TapeNative.IsAvailable(features, noFunctions), Is.False);
            Assert.That(TapeNative.IsAvailable(features, () => false), Is.False);
            Assert.That(TapeNative.IsAvailable(features, () => true), Is.True);
        });
    }

    [Test]
    public void TheBatchStructsHaveTheLayoutOfTheSdk()
    {
        if (IntPtr.Size != 8)
        {
            Assert.Ignore("The SDK asserts the layout on the 64-bit platforms.");
        }

        Assert.Multiple(() =>
        {
            Assert.That(Marshal.SizeOf<TapeNative.ValueNative>(), Is.EqualTo(16));
            Assert.That(Marshal.SizeOf<TapeNative.RecordNative>(), Is.EqualTo(56));
            Assert.That(Offset<TapeNative.RecordNative>("Symbol"), Is.EqualTo(8));
            Assert.That(Offset<TapeNative.RecordNative>("TimeMillis"), Is.EqualTo(24));
            Assert.That(Offset<TapeNative.RecordNative>("InstrumentId"), Is.EqualTo(32));
            Assert.That(Offset<TapeNative.RecordNative>("ValueCount"), Is.EqualTo(44));
            Assert.That(Offset<TapeNative.RecordNative>("Values"), Is.EqualTo(48));
        });
    }

    [Test]
    public void ATextTapeHasTheRecordsWritten()
    {
        var file = TempFile("content.txt");
        using (var writer = TapeWriter.Open(file + "[format=text,time=none]"))
        {
            WriteQuoteAndTrade(writer, 0);
            Assert.That(writer.Close(), Is.EqualTo(TapeCloseOutcome.Written));
        }

        var lines = File.ReadAllLines(file);
        var records = lines.Where(line => !IsHeader(line)).ToList();
        var quote = records.Single(line => line.StartsWith("Quote\t", StringComparison.Ordinal)).Split('\t');
        var quoteHeader = lines.Single(line => line.StartsWith("=Quote\t", StringComparison.Ordinal)).Split('\t');
        Assert.Multiple(() =>
        {
            Assert.That(lines[0], Does.StartWith("==DXP3\t").And.Contain(TapeWriter.QdVersion));
            Assert.That(records, Has.Count.EqualTo(2));
            Assert.That(quote[1], Is.EqualTo("AAPL"));
            Assert.That(Value(quote, quoteHeader, "BidPrice"), Is.EqualTo("10.5"));
            Assert.That(Value(quote, quoteHeader, "BidSize"), Is.EqualTo("100"));
            Assert.That(Value(quote, quoteHeader, "AskPrice"), Is.EqualTo("10.75"));
            Assert.That(Value(quote, quoteHeader, "AskSize"), Is.EqualTo("NaN"));
            Assert.That(records[1], Does.StartWith("Trade\tIBM\t"));
        });
    }

    [Test]
    public void ATextTapeHasTheBytesOfQd() =>
        CheckBytesOfQd("[format=text,time=none]", "bytes.txt");

    [Test]
    public void ABinaryTapeHasTheBytesOfQd() =>
        CheckBytesOfQd("[format=binary,time=none]", "bytes.qds");

    [Test]
    public void ATextTapeReadsBackWithTheSameEvents() =>
        CheckReadBack("[format=text]", "read-back.txt");

    [Test]
    public void ABinaryTapeReadsBackWithTheSameEvents() =>
        CheckReadBack("[format=binary]", "read-back.qds");

    [Test]
    public void ACompressedTapeReadsBackWithTheSameEvents() =>
        CheckReadBack(string.Empty, "read-back.qds.gz");

    [Test]
    public void ATextTapeRejectsTheRecordsWithSerializedObjects()
    {
        var message = TapeRecord.Find("Message");
        var configuration = TapeRecord.Find("Configuration");
        Assert.Multiple(() =>
        {
            foreach (var format in new[] { "text", "csv" })
            {
                using var writer = TapeWriter.Open(TempFile(format + ".txt") + $"[format={format}]");
                Assert.Throws<TapeException>(() => writer.BeginRecord(message, "AAPL"), format);
                Assert.Throws<TapeException>(() => writer.BeginRecord(configuration, "AAPL"), format);
            }
        });
    }

    [Test]
    public void AnAddressThatTheWriterDoesNotSupportFailsToOpen()
    {
        var file = TempFile("bad.qds");
        Assert.Multiple(() =>
        {
            foreach (var options in new[] { "[format=foo]", "[unknown=1]", "[compression=foo]" })
            {
                var e = Assert.Throws<TapeException>(() => TapeWriter.Open(file + options), options);
                Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.Open), options);
                Assert.That(e.Message, Is.Not.Empty, options);
            }

            var missing = Path.Combine(TempFile("no-such-dir"), "tape.qds");
            Assert.That(
                Assert.Throws<TapeException>(() => TapeWriter.Open(missing))!.Code,
                Is.EqualTo(TapeErrorCode.Open));
            Assert.Throws<ArgumentException>(() => TapeWriter.Open("a\0b.qds"));
            Assert.Throws<ArgumentNullException>(() => TapeWriter.Open(null!));
        });
    }

    [Test]
    public void TheMessageOfAnOpenErrorHasNoCredentials()
    {
        // The native message quotes the path of the file that it cannot create.
        var address = Path.Combine(TempFile("no-such-dir"), "token=S3CR3T", "tape.qds");
        var e = Assert.Throws<TapeException>(() => TapeWriter.Open(address));
        Assert.Multiple(() =>
        {
            Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.Open));
            Assert.That(e.Message, Does.Contain("no-such-dir"));
            Assert.That(e.Message, Does.Contain("token=****"));
            Assert.That(e.Message, Does.Not.Contain("S3CR3T"));
        });
    }

    [Test]
    public void AnUnknownFieldIsATapeException()
    {
        using var writer = TapeWriter.Open(TempFile("fields.txt") + "[format=text,time=none]");
        var quote = TapeRecord.Find("Quote");
        Assert.Multiple(() =>
        {
            var e = Assert.Throws<TapeException>(() => writer.FindField(quote, "NoSuchField"));
            Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.InvalidArgument));
            e = Assert.Throws<TapeException>(() => writer.FindFields(quote, "BidPrice", "NoSuchField"));
            Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.InvalidArgument));
            Assert.That(e.Message, Does.Contain("NoSuchField"));
            Assert.That(writer.LastError?.Code, Is.EqualTo(TapeErrorCode.InvalidArgument));
            Assert.That(writer.FindFields(quote), Is.Empty);
            Assert.Throws<ArgumentException>(() => writer.FindField(quote, "Bid\0Price"));
            Assert.Throws<ArgumentNullException>(() => writer.FindFields(quote, "BidPrice", null!));
        });
    }

    [Test]
    public void TheFieldsOfTheTimeComeFirstWithTimeField()
    {
        var quote = TapeRecord.Find("Quote");
        var bidPrice = quote.Fields.Single(field => field.Name == "BidPrice").Index;
        using var withTime = TapeWriter.Open(TempFile("time-field.txt") + "[format=text,time=field]");
        using var withoutTime = TapeWriter.Open(TempFile("time-none.txt") + "[format=text,time=none]");
        Assert.Multiple(() =>
        {
            Assert.That(withTime.FindFields(quote, "EventTime", "EventSequence"), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(withTime.FindField(quote, "BidPrice"), Is.EqualTo(bidPrice + 2));
            Assert.That(withoutTime.FindField(quote, "BidPrice"), Is.EqualTo(bidPrice));
        });
    }

    [Test]
    public void AFailedCallInsideARecordFailsTheRecordAndTheWriterGoesOn()
    {
        var file = TempFile("record-errors.txt");
        using (var writer = TapeWriter.Open(file + "[format=text,time=none]"))
        {
            var quote = TapeRecord.Find("Quote");
            var bidPrice = writer.FindField(quote, "BidPrice");

            Assert.Multiple(() =>
            {
                // No record open.
                Assert.That(Code(() => writer.SetDouble(bidPrice, 1.0)), Is.EqualTo(TapeErrorCode.InvalidState));
                Assert.That(Code(writer.EndRecord), Is.EqualTo(TapeErrorCode.InvalidState));

                // A field of another serial type fails the record at its end.
                writer.BeginRecord(quote, "BAD");
                Assert.That(Code(() => writer.SetInt(bidPrice, 1)), Is.EqualTo(TapeErrorCode.InvalidArgument));
                Assert.That(Code(() => writer.SetDouble(int.MaxValue, 1.0)), Is.EqualTo(TapeErrorCode.InvalidArgument));
                Assert.That(Code(writer.EndRecord), Is.EqualTo(TapeErrorCode.InvalidArgument));

                // A second begin fails, and so does the open record at its end.
                writer.BeginRecord(quote, "TWICE");
                Assert.That(
                    Code(() => writer.BeginRecord(quote, "AGAIN")),
                    Is.EqualTo(TapeErrorCode.InvalidState));
                Assert.That(Code(writer.EndRecord), Is.EqualTo(TapeErrorCode.InvalidState));
            });

            writer.BeginRecord(quote, "GOOD");
            writer.SetDouble(bidPrice, 1.5);
            writer.EndRecord();

            // WriteRecord ends the record after a failed setter, so the next record is written.
            var e = Assert.Throws<TapeException>(() => writer.WriteRecord(quote, "BAD2", w =>
            {
                w.SetInt(bidPrice, 1);
                w.SetDouble(bidPrice, 2.5);
            }));
            Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.InvalidArgument));

            // A record whose setter throws another exception is not written either.
            Assert.Throws<InvalidOperationException>(() => writer.WriteRecord(quote, "THROWN", w =>
            {
                w.SetDouble(bidPrice, 3.5);
                throw new InvalidOperationException("thrown by the setter");
            }));

            writer.WriteRecord(quote, "GOOD2", w => w.SetDouble(bidPrice, 2.5));
            Assert.That(writer.Close(), Is.EqualTo(TapeCloseOutcome.Written));
        }

        var symbols = RecordsOfTextTape(file).Select(line => line.Split('\t')[1]);
        Assert.That(symbols, Is.EqualTo(new[] { "GOOD", "GOOD2" }));
    }

    [Test]
    public void ABatchWritesTheRecordsThatDoNotFail()
    {
        var file = TempFile("batch-errors.txt");
        using (var writer = TapeWriter.Open(file + "[format=text,time=none]"))
        {
            var quote = TapeRecord.Find("Quote");
            var bidPrice = writer.FindField(quote, "BidPrice");
            var good = new TapeValue[bidPrice + 1];
            good[bidPrice] = TapeValue.FromNumber(WideInteger(2));
            var bad = (TapeValue[])good.Clone();
            bad[bidPrice] = TapeValue.FromString("2");
            var records = new[]
            {
                new TapeBatchRecord(quote, "ONE", good),
                new TapeBatchRecord(quote, "BAD", bad),
                new TapeBatchRecord(quote, "TWO", good),
            };

            var e = Assert.Throws<TapeException>(() => writer.WriteBatch(records));
            Assert.Multiple(() =>
            {
                Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.InvalidArgument));
                Assert.That(
                    e.RecordErrors,
                    Is.EqualTo(new TapeErrorCode?[] { null, TapeErrorCode.InvalidArgument, null }));
            });

            // An empty batch only ends the batch.
            writer.WriteBatch(Array.Empty<TapeBatchRecord>());
            writer.Close();
        }

        var symbols = RecordsOfTextTape(file).Select(line => line.Split('\t')[1]);
        Assert.That(symbols, Is.EqualTo(new[] { "ONE", "TWO" }));
    }

    [Test]
    public void AClosedWriterFailsItsCallsAndClosesOnce()
    {
        var writer = TapeWriter.Open(TempFile("closed.qds") + "[time=none]");
        var quote = TapeRecord.Find("Quote");
        writer.BeginRecord(quote, "OPEN");
        Assert.Multiple(() =>
        {
            Assert.That(writer.Close(), Is.EqualTo(TapeCloseOutcome.RecordDiscarded));
            Assert.That(writer.Close(), Is.EqualTo(TapeCloseOutcome.RecordDiscarded));
            Assert.That(Code(() => writer.BeginRecord(quote, "LATE")), Is.EqualTo(TapeErrorCode.InvalidState));
            Assert.That(Code(writer.EndBatch), Is.EqualTo(TapeErrorCode.InvalidState));
            var e = Assert.Throws<TapeException>(() =>
                writer.WriteBatch(new[] { new TapeBatchRecord(quote, "LATE", Array.Empty<TapeValue>()) }));
            Assert.That(e!.Code, Is.EqualTo(TapeErrorCode.InvalidState));
            Assert.That(e.RecordErrors, Is.EqualTo(new TapeErrorCode?[] { TapeErrorCode.InvalidState }));

            // The fields can still be found.
            Assert.That(writer.FindField(quote, "BidPrice"), Is.GreaterThanOrEqualTo(0));
        });

        writer.Dispose();
        writer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => writer.BeginRecord(quote, "DISPOSED"));
        Assert.Throws<ObjectDisposedException>(() => writer.Close());
    }

    [Test]
    public void TheEmptyStringAndTheNullStringDiffer()
    {
        var file = TempFile("strings.txt");
        int description;
        using (var writer = TapeWriter.Open(file + "[format=text,time=none]"))
        {
            var profile = TapeRecord.Find("Profile");
            description = writer.FindField(profile, "Description");
            writer.WriteRecord(profile, "NULL", w => w.SetString(description, null));
            writer.WriteRecord(profile, "EMPTY", w => w.SetString(description, string.Empty));
            var values = new TapeValue[description + 1];
            values[description] = TapeValue.FromString(string.Empty);
            writer.WriteBatch(new[] { new TapeBatchRecord(profile, "BATCH-EMPTY", values) });
            values[description] = TapeValue.Null;
            writer.WriteBatch(new[] { new TapeBatchRecord(profile, "BATCH-NULL", values) });
            writer.WriteRecord(profile, "TEXT", w => w.SetString(description, "Äpfel & Co"));
            writer.Close();
        }

        var records = RecordsOfTextTape(file);
        string Field(string symbol) =>
            records.Select(line => line.Split('\t')).Single(line => line[1] == symbol)[description + 2];

        // A text tape writes the null string as \NULL, quotes the empty string and escapes the chars beyond ASCII.
        Assert.Multiple(() =>
        {
            Assert.That(Field("NULL"), Is.EqualTo("\\NULL"));
            Assert.That(Field("BATCH-NULL"), Is.EqualTo("\\NULL"));
            Assert.That(Field("EMPTY"), Is.EqualTo("\"\""));
            Assert.That(Field("BATCH-EMPTY"), Is.EqualTo("\"\""));
            Assert.That(Field("TEXT"), Is.EqualTo("\"\\u00C4pfel & Co\""));
        });
    }

    [Test]
    public void ALongSymbolAndStringAreWritten()
    {
        var file = TempFile("long.txt");
        var symbol = new string('S', 1000);
        var text = new string('x', 5000);
        int description;
        using (var writer = TapeWriter.Open(file + "[format=text,time=none]"))
        {
            var profile = TapeRecord.Find("Profile");
            description = writer.FindField(profile, "Description");
            writer.WriteRecord(profile, symbol, w => w.SetString(description, text));
            var values = new TapeValue[description + 1];
            values[description] = TapeValue.FromString(text);
            writer.WriteBatch(new[] { new TapeBatchRecord(profile, symbol + "B", values) });
            writer.Close();
        }

        var records = RecordsOfTextTape(file).Select(line => line.Split('\t')).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(records.Select(line => line[1]), Is.EqualTo(new[] { symbol, symbol + "B" }));
            Assert.That(records.Select(line => line[description + 2]), Is.All.EqualTo(text));
        });
    }

    [Test]
    public void ABatchWritesTextBeyondAsciiAndReusesItsBuffers()
    {
        var file = TempFile("batch-reuse.txt");
        int description;
        using (var writer = TapeWriter.Open(file + "[format=text,time=none]"))
        {
            var profile = TapeRecord.Find("Profile");
            description = writer.FindField(profile, "Description");
            var values = new TapeValue[description + 1];
            values[description] = TapeValue.FromString("Äpfel & Ж");
            var first = new TapeBatchRecord(profile, "ÄBC", values);

            // The record has the values given to it: a later change of the array does not change it.
            values[description] = TapeValue.FromString("changed");
            writer.WriteBatch(new[] { first, new TapeBatchRecord(profile, "SECOND", values) });

            // A smaller batch after a larger one: the fields after its values are not set, nothing is left of the
            // values of the batch before.
            writer.WriteBatch(new[] { new TapeBatchRecord(profile, "SHORT", new TapeValue[1]) });
            writer.Close();
        }

        var records = RecordsOfTextTape(file).Select(line => line.Split('\t')).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(records.Select(line => line[1]), Is.EqualTo(new[] { "\\u00C4BC", "SECOND", "SHORT" }));
            Assert.That(
                records.Select(line => line[description + 2]),
                Is.EqualTo(new[] { "\"\\u00C4pfel & \\u0416\"", "changed", "\\NULL" }));
        });
    }

    [Test]
    public void TapeValuesCompareByContent() =>
        Assert.Multiple(() =>
        {
            Assert.That(TapeValue.Null, Is.EqualTo(default(TapeValue)).And.EqualTo(TapeValue.FromNumber(0)));
            Assert.That(TapeValue.FromString(null), Is.EqualTo(TapeValue.Null));
            Assert.That(TapeValue.FromString(string.Empty), Is.Not.EqualTo(TapeValue.Null));
            // The operators themselves, not the Equals of the constraint.
            var operators = new[]
            {
                TapeValue.FromString("a") == TapeValue.FromString("a"),
                TapeValue.FromNumber(1) != TapeValue.FromNumber(2),
            };
            Assert.That(operators, Is.All.True);
            Assert.That(TapeValue.FromNumber(-5).ToString(), Is.EqualTo("-5"));
            Assert.That(TapeValue.FromString("a").ToString(), Is.EqualTo("\"a\""));
            Assert.That(TapeValue.FromString("a").Number, Is.EqualTo(0));
            Assert.That(TapeValue.FromNumber(7).Text, Is.Null);
        });

    /// <summary>
    /// The raw WideDecimal of QD of an integer: the significand shifted left by 8 bits and the rank 128.
    /// </summary>
    private static long WideInteger(long value) =>
        (value << 8) | 128;

    private static int Offset<T>(string field) =>
        Marshal.OffsetOf<T>(field).ToInt32();

    private static TapeErrorCode Code(Action call) =>
        Assert.Throws<TapeException>(call)!.Code;

    private static string Value(string[] record, string[] header, string field) =>
        record[Array.IndexOf(header, field)];

    /// <summary>
    /// Writes a Quote of AAPL by calls and a Trade of IBM in a batch, in one batch of the tape.
    /// </summary>
    private static void WriteQuoteAndTrade(TapeWriter writer, long timeMillis)
    {
        var quote = TapeRecord.Find("Quote");
        var fields = writer.FindFields(quote, "BidPrice", "BidSize", "AskPrice", "AskSize");
        writer.BeginRecord(quote, "AAPL", 0, timeMillis);
        writer.SetDouble(fields[0], 10.5);
        writer.SetDouble(fields[1], 100.0);
        writer.SetDouble(fields[2], 10.75);
        writer.SetDouble(fields[3], double.NaN);
        writer.EndRecord();

        // A batch record gives the values of the fields of the writer from 0: look up their numbers.
        var trade = TapeRecord.Find("Trade");
        var names = new[]
        {
            "Time", "Sequence", "ExchangeCode", "TradeId", "Price", "Size", "Tick", "Change", "DayId", "DayVolume",
            "DayTurnover", "Flags",
        };
        var numbers = writer.FindFields(trade, names);
        var values = new TapeValue[numbers.Max() + 1];
        for (var i = 0; i < names.Length; i++)
        {
            values[numbers[i]] = names[i] switch
            {
                "Price" => TapeValue.FromNumber(WideInteger(150)),
                "Size" => TapeValue.FromNumber(WideInteger(7)),
                // The raw WideDecimal of NaN is 0, the value of a field that is not set.
                _ => TapeValue.Null,
            };
        }

        writer.WriteBatch(new[] { new TapeBatchRecord(trade, "IBM", values, 0, timeMillis) });
    }

    /// <summary>
    /// Publishes the same Quote and Trade through a publisher endpoint with a tape connector: the tape that QD writes.
    /// </summary>
    private static void WriteWithQd(string address)
    {
        using var endpoint = DXEndpoint.NewBuilder()
            .WithRole(DXEndpoint.Role.Publisher)
            // Without a subscription a publisher drops its events; the wildcard subscribes the tape to everything.
            .WithProperty(DXEndpoint.DXFeedWildcardEnableProperty, "true")
            .Build();
        endpoint.Connect("tape:" + address);
        var quote = new Quote("AAPL") { BidPrice = 10.5, BidSize = 100, AskPrice = 10.75 };
        var trade = new Trade("IBM") { Price = 150, Size = 7 };
        endpoint.GetPublisher().PublishEvents(quote, trade);
        endpoint.AwaitProcessed();
        endpoint.CloseAndAwaitTermination();
    }

    /// <summary>
    /// Asserts that the tape of the writer has the bytes of the tape of QD. On some builds of the SDK, QD names the
    /// versions of its other modules after its own in the header (<c>QDS-3.359+file-UNKNOWN</c>) and the writer names
    /// only its own: then the tapes have the same bytes after the version, and a binary header may differ in front of
    /// it only in the lengths and their encodings.
    /// </summary>
    private static void AssertSameTape(byte[] actual, byte[] expected)
    {
        if (actual.SequenceEqual(expected))
        {
            return;
        }

        var version = System.Text.Encoding.ASCII.GetBytes(TapeWriter.QdVersion);
        var at = IndexOf(actual, version);
        var qdAt = IndexOf(expected, version);
        Assert.That(at >= 0 && qdAt >= 0, Is.True, "a tape does not name the version of QD");
        var tail = actual.Skip(at + version.Length).ToArray();
        var qdRest = expected.Skip(qdAt + version.Length).ToArray();
        Assert.That(qdRest, Has.Length.GreaterThanOrEqualTo(tail.Length), "the tapes differ after the version");
        Assert.That(qdRest.Skip(qdRest.Length - tail.Length), Is.EqualTo(tail), "the tapes differ after the version");
        var suffix = qdRest.Take(qdRest.Length - tail.Length).ToArray();
        Assert.That(
            suffix.Length > 0 && suffix[0] == '+' && suffix.All(b => b > 0x20 && b < 0x7F),
            Is.True,
            "the tapes differ in more than the modules of the version of QD");
        var magic = System.Text.Encoding.ASCII.GetBytes("DXP3");
        var head = actual.Take(at).ToArray();
        var qdHead = expected.Take(qdAt).ToArray();
        var magicAt = IndexOf(head, magic);
        var qdMagicAt = IndexOf(qdHead, magic);
        var binary = head.Length > 0 && head[head.Length - 1] != '=';
        var versionLength = binary ? 1 : 0;
        Assert.That(
            head.Skip(magicAt).Take(head.Length - versionLength - magicAt),
            Is.EqualTo(qdHead.Skip(qdMagicAt).Take(qdHead.Length - versionLength - qdMagicAt)),
            "the headers differ in front of the version");
    }

    private static int IndexOf(byte[] bytes, byte[] part)
    {
        for (var i = 0; i + part.Length <= bytes.Length; i++)
        {
            if (bytes.Skip(i).Take(part.Length).SequenceEqual(part))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsHeader(string line) =>
        line.Length > 0 && line[0] == '=';

    private static List<string> RecordsOfTextTape(string file) =>
        File.ReadAllLines(file).Where(line => !IsHeader(line)).ToList();

    private void CheckBytesOfQd(string options, string name)
    {
        var qdFile = TempFile("qd-" + name);
        WriteWithQd(qdFile + options);
        var file = TempFile(name);
        using (var writer = TapeWriter.Open("tape:" + file + options))
        {
            WriteQuoteAndTrade(writer, 0);
            writer.Close();
        }

        AssertSameTape(File.ReadAllBytes(file), File.ReadAllBytes(qdFile));
    }

    private void CheckReadBack(string options, string name)
    {
        var file = TempFile(name);
        using (var writer = TapeWriter.Open(file + options))
        {
            WriteQuoteAndTrade(writer, 1_700_000_000_000);
            Assert.That(writer.Close(), Is.EqualTo(TapeCloseOutcome.Written));
        }

        var events = new ConcurrentQueue<IEventType>();
        void Collect(IEnumerable<IEventType> list)
        {
            foreach (var e in list)
            {
                events.Enqueue(e);
            }
        }

        using (var reader = DXEndpoint.Create(DXEndpoint.Role.StreamFeed))
        {
            using var quotes = reader.GetFeed().CreateSubscription(typeof(Quote));
            using var trades = reader.GetFeed().CreateSubscription(typeof(Trade));
            quotes.AddEventListener(Collect);
            trades.AddEventListener(Collect);
            quotes.AddSymbols("AAPL");
            trades.AddSymbols("IBM");
            reader.Connect("file:" + file + "[speed=max]");
            reader.AwaitNotConnected();
            reader.CloseAndAwaitTermination();
        }

        var quote = events.OfType<Quote>().Single();
        var trade = events.OfType<Trade>().Single();
        Assert.Multiple(() =>
        {
            Assert.That((quote.BidPrice, quote.BidSize, quote.AskPrice), Is.EqualTo((10.5, 100.0, 10.75)));
            Assert.That(quote.AskSize, Is.NaN);
            Assert.That((trade.Price, trade.Size), Is.EqualTo((150.0, 7.0)));
            Assert.That(trade.Change, Is.NaN);
        });
    }

    /// <summary>
    /// A file in the temporary directory, unique to this process and test, deleted after the test.
    /// </summary>
    private string TempFile(string name)
    {
        var file = Path.Combine(
            Path.GetTempPath(),
            $"dxfeed-graal-net-tape-{_run}-{TestContext.CurrentContext.Test.Name}-{name}");
        _files.Add(file);
        return file;
    }
}
