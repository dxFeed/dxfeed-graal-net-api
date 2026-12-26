// <copyright file="TapeWriter.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Text;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Tape;

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// A writer of a QD tape file, binary or text: the records of the default dxFeed scheme of the QD version of the
/// library (<see cref="QdVersion"/>) written by the native code of the Graal Native SDK, without an endpoint.
/// The bytes of the tape are those that QD writes for the same records and batches, so the tape reads back through the
/// <c>file:</c> address of an endpoint, as any QD tape.
/// <para>
/// The records and their fields are those of QD, not events: a record is found by name with
/// <see cref="TapeRecord.Find"/> (<c>Quote</c>, <c>Trade</c>, <c>Quote&amp;Q</c>, <c>Trade.1min</c>), and the fields
/// that a writer numbers, such as <c>BidPrice</c>, with <see cref="FindField"/> or <see cref="FindFields"/>.
/// <see cref="TapeRecord.Fields"/> lists the fields of the scheme with their <see cref="TapeSerialType"/>, which
/// decides the setter of each field.
/// </para>
/// <para>
/// A record is written by calls: <see cref="BeginRecord"/>, the setters of its fields (a field that is not set is 0,
/// or the null string) and <see cref="EndRecord"/>, or with <see cref="WriteRecord"/>; <see cref="EndBatch"/> ends a
/// batch of records, as one <c>PublishEvents</c> call does in QD. Or records are written in a batch:
/// <see cref="WriteBatch"/> takes <see cref="TapeBatchRecord"/>s. The two ways make the same bytes and can be mixed.
/// </para>
/// <para>
/// A call that fails inside a record (between <see cref="BeginRecord"/> and <see cref="EndRecord"/>) makes the record
/// fail at its end: <see cref="EndRecord"/> throws the first error of the record and does not write it, and the writer
/// goes on with the next record. So call <see cref="EndRecord"/> after a failed setter too: a record stays open until
/// then. An error of the file (<see cref="TapeErrorCode.Io"/>) is sticky: every later call throws it.
/// </para>
/// <para>
/// The writer writes the file on a thread of its own through two buffers, and a call waits only when both are full.
/// It is not thread-safe: one thread at a time uses it. Call <see cref="Close"/> to get the last error of the file;
/// <see cref="Dispose"/> closes an open writer too, but loses the error of that close.
/// </para>
/// <para>
/// The tape writer of the Graal Native SDK is experimental: it needs the version 3.21.0 or later of the library with
/// the advanced revision of this API, and it may change in a later version.
/// </para>
/// </summary>
/// <example>
/// <code>
/// var quote = TapeRecord.Find("Quote");
/// using var writer = TapeWriter.Open("quotes.txt[format=text,time=none]");
/// var fields = writer.FindFields(quote, "BidPrice", "AskPrice");
/// writer.BeginRecord(quote, "AAPL");
/// writer.SetDouble(fields[0], 189.5);
/// writer.SetDouble(fields[1], 189.52);
/// writer.EndRecord();
/// writer.EndBatch();
/// writer.Close();
/// </code>
/// </example>
public sealed class TapeWriter : IDisposable
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    private readonly TapeWriterHandle _handle;

    // The UTF-8 bytes of a symbol or a string of the record calls; never empty, so a pinned pointer is never null.
    private byte[] _bytes = new byte[256];

    // The memory of WriteBatch, kept between the calls.
    private TapeNative.RecordNative[] _records = new TapeNative.RecordNative[1];
    private TapeNative.ValueNative[] _values = new TapeNative.ValueNative[1];
    private int[] _codes = new int[1];
    private byte[] _batchBytes = new byte[1];

    private TapeWriter(TapeWriterHandle handle) =>
        _handle = handle;

    /// <summary>
    /// Gets a value indicating whether the native library has the tape writer for this API: the Graal Native SDK 3.21.0
    /// or later with the advanced revision of this API.
    /// <para>
    /// The check creates the isolate if the API has not created it yet.
    /// </para>
    /// </summary>
    public static bool IsAvailable =>
        TapeNative.IsAvailable(FeatureNative.Default);

    /// <summary>
    /// Gets the version of QD whose default dxFeed scheme the writer writes, as the header of a tape has it, such as
    /// <c>QDS-3.358</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">If the native library has no tape writer for this API.</exception>
    public static string QdVersion
    {
        get
        {
            TapeNative.Require(FeatureNative.Default);
            return TapeNative.StaticString(TapeNative.Import.GetQdVersion(out var version), version) ?? string.Empty;
        }
    }

    /// <summary>
    /// Gets the error of the last failed call of the writer, or <c>null</c> when no call failed. A call that succeeds
    /// does not clear it; an error of the file stays until the writer is disposed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public TapeException? LastError
    {
        get
        {
            var error = GetError();
            return error.Code == 0 ? null : error;
        }
    }

    /// <summary>
    /// Opens a writer of a tape: creates or truncates its file.
    /// <para>
    /// The address is the one of a QD tape: an optional <c>tape:</c> prefix, the name of the file and its options in
    /// square brackets, such as <c>quotes.txt[format=text,time=none]</c>:
    /// </para>
    /// <list type="bullet">
    /// <item><c>format</c>: <c>binary</c> (the default) or <c>text</c> (a line per record, its times in the local time
    /// zone);</item>
    /// <item><c>time</c>: <c>message</c> (heartbeats, the default of the binary format), <c>none</c>, or <c>field</c>
    /// (the fields <c>EventTime</c> and <c>EventSequence</c> in front of the fields of each record, the default of the
    /// text format);</item>
    /// <item><c>saveAs</c>: <c>raw_data</c>;</item>
    /// <item><c>opt</c>: <c>hs</c> (the default: the event flags are written) or empty.</item>
    /// </list>
    /// <para>
    /// It also takes these options of QD:
    /// </para>
    /// <list type="bullet">
    /// <item><c>compression</c>: <c>none</c>, <c>gzip</c> or <c>zip</c>; without it a file name that ends in
    /// <c>.gz</c> or <c>.zip</c> compresses the tape;</item>
    /// <item><c>time</c>: <c>long</c> or <c>text</c> (the times go to a <c>.time</c> file next to the tape);</item>
    /// <item><c>saveAs</c>: <c>ticker_data</c>, <c>stream_data</c>, <c>history_data</c> or another message type of
    /// QD;</item>
    /// <item><c>format</c>: <c>csv</c> or <c>blob:&lt;record&gt;:&lt;symbol&gt;</c>;</item>
    /// <item><c>split</c>, with the <c>~</c> marker in the name of the file, <c>storageTime</c>, <c>storageSize</c>
    /// (these two delete the oldest files of the split tape) and <c>tmpDir</c>;</item>
    /// <item><c>dxscheme.bat</c>: <c>seconds</c> or <c>millis</c>; with <c>millis</c> the fields <c>BidTime</c> and
    /// <c>AskTime</c> are set with <see cref="SetLong"/>, whatever <see cref="TapeRecord.Fields"/> says.</item>
    /// </list>
    /// <para>
    /// Another option or value, and a file that cannot be created, are errors. A split tape creates its files later, so
    /// such an error of a file comes from a later call or from <see cref="Close"/>.
    /// </para>
    /// <para>
    /// Open files only. The native library also takes the network addresses <c>host:port</c> and <c>:port</c>, but
    /// this class does not support them: it does not tell the state of the connection, and the records that the
    /// connection drops are lost without an error. A file whose name looks like such an address, as
    /// <c>quotes:2026</c>, needs the prefix: <c>tape:quotes:2026</c>.
    /// </para>
    /// </summary>
    /// <param name="address">The address of the tape.</param>
    /// <returns>The writer.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="address"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If <paramref name="address"/> contains a NUL character.</exception>
    /// <exception cref="TapeException">If the writer cannot be opened (<see cref="TapeErrorCode.Open"/>); the message
    /// tells why.</exception>
    /// <exception cref="NotSupportedException">If the native library has no tape writer for this API.</exception>
    public static TapeWriter Open(string address) =>
        Open(address, FeatureNative.Default);

    /// <summary>
    /// Finds a field of a record by its name, as the setters of this writer number it.
    /// <para>
    /// The fields are those of <see cref="TapeRecord.Fields"/> in their order, except with <c>time=field</c>: then
    /// <c>EventTime</c> (0) and <c>EventSequence</c> (1) come first and the other fields follow from 2.
    /// </para>
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="name">The name of the field, such as <c>BidPrice</c>.</param>
    /// <returns>The number of the field for this writer.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If <paramref name="name"/> contains a NUL character.</exception>
    /// <exception cref="TapeException">If the record has no such field
    /// (<see cref="TapeErrorCode.InvalidArgument"/>).</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public int FindField(TapeRecord record, string name)
    {
        if (name == null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        var namePtr = GlossaryNative.ToUtf8(name, nameof(name));
        try
        {
            Check(TapeNative.Import.FindField(_handle, record.Index, namePtr, out var field));
            return field;
        }
        finally
        {
            GlossaryNative.FreeUtf8(namePtr);
        }
    }

    /// <summary>
    /// Finds several fields of a record by their names, as <see cref="FindField"/> finds each of them. It can be called
    /// with a record open, which it leaves as it is.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="names">The names of the fields.</param>
    /// <returns>The numbers of the fields for this writer, in the order of the names.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="names"/> or one of them is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If a name contains a NUL character.</exception>
    /// <exception cref="TapeException">If a name is not a field of the record
    /// (<see cref="TapeErrorCode.InvalidArgument"/>); the message names the first such name.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public unsafe int[] FindFields(TapeRecord record, params string[] names)
    {
        if (names == null)
        {
            throw new ArgumentNullException(nameof(names));
        }

        var pointers = new nint[Math.Max(names.Length, 1)];
        var fields = new int[names.Length];
        try
        {
            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i] ?? throw new ArgumentNullException(nameof(names), "A name of a field is null.");
                pointers[i] = GlossaryNative.ToUtf8(name, nameof(names));
            }

            fixed (nint* namesPtr = pointers)
            {
                fixed (int* fieldsPtr = fields)
                {
                    Check(TapeNative.Import.FindFields(
                        _handle,
                        record.Index,
                        names.Length == 0 ? null : namesPtr,
                        names.Length,
                        names.Length == 0 ? null : fieldsPtr));
                }
            }

            return fields;
        }
        finally
        {
            foreach (var pointer in pointers)
            {
                GlossaryNative.FreeUtf8(pointer);
            }
        }
    }

    /// <summary>
    /// Opens a record: its fields start as 0 (the null string for the strings) until they are set.
    /// <para>
    /// The event flags that the tape does not carry are dropped, as in QD: all of them with an empty <c>opt</c>, all
    /// but <c>TxPending</c>, <c>RemoveEvent</c>, <c>SnapshotBegin</c>, <c>SnapshotEnd</c>, <c>SnapshotSnip</c> and
    /// <c>SnapshotMode</c> with <c>opt=hs</c>. A record with <c>RemoveEvent</c> keeps only its time in the tape.
    /// </para>
    /// <para>
    /// With <c>time=message</c> the heartbeats of the tape carry the time of the event (the wall clock until a record
    /// has a time); with <c>time=field</c> it sets the fields <c>EventTime</c> and <c>EventSequence</c>.
    /// </para>
    /// <para>
    /// With a record already open, the call fails and that record fails at its end.
    /// </para>
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="symbol">The symbol.</param>
    /// <param name="eventFlags">The event flags (<see cref="Events.EventFlags"/>).</param>
    /// <param name="timeMillis">The time of the event in milliseconds since the epoch, 0 for none.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> is <c>null</c>.</exception>
    /// <exception cref="TapeException">If the call failed: a record already open or a closed writer
    /// (<see cref="TapeErrorCode.InvalidState"/>), or an error of the file.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public unsafe void BeginRecord(TapeRecord record, string symbol, int eventFlags = 0, long timeMillis = 0)
    {
        if (symbol == null)
        {
            throw new ArgumentNullException(nameof(symbol));
        }

        var length = Encode(symbol);
        fixed (byte* bytes = _bytes)
        {
            Check(TapeNative.Import.BeginRecord(_handle, record.Index, bytes, length, eventFlags, timeMillis));
        }
    }

    /// <summary>
    /// Sets a field of the open record from an int: a field of the serial types <c>COMPACT_INT</c>, <c>DECIMAL</c>
    /// (its raw value), <c>TIME_SECONDS</c>, <c>SEQUENCE</c>, <c>DATE</c> and <c>SHORT_STRING</c> (its code), or a
    /// <c>UTF_CHAR</c> field (a code point).
    /// <para>
    /// The writer does not convert between the serial types: a field of another type fails the record.
    /// </para>
    /// </summary>
    /// <param name="field">The number of the field for this writer (<see cref="FindField"/>).</param>
    /// <param name="value">The value.</param>
    /// <exception cref="TapeException">If the call failed: no record open (<see cref="TapeErrorCode.InvalidState"/>),
    /// a field out of range or of another serial type (<see cref="TapeErrorCode.InvalidArgument"/>: the record fails at
    /// its end), or an error of the file.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void SetInt(int field, int value) =>
        Check(TapeNative.Import.SetInt(_handle, field, value));

    /// <summary>
    /// Sets a field of the open record from a long: a field of the serial types <c>LONG</c>, <c>TIME_MILLIS</c> and
    /// <c>WIDE_DECIMAL</c> (its raw value).
    /// </summary>
    /// <param name="field">The number of the field for this writer (<see cref="FindField"/>).</param>
    /// <param name="value">The value.</param>
    /// <exception cref="TapeException">If the call failed, as <see cref="SetInt"/>.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void SetLong(int field, long value) =>
        Check(TapeNative.Import.SetLong(_handle, field, value));

    /// <summary>
    /// Sets a <c>WIDE_DECIMAL</c> field of the open record (such as <c>BidPrice</c>) from its raw value, the
    /// <c>long</c> of QD's <c>WideDecimal</c>: an integer <c>n</c> is <c>n &lt;&lt; 8 | 128</c>.
    /// </summary>
    /// <param name="field">The number of the field for this writer (<see cref="FindField"/>).</param>
    /// <param name="raw">The raw value.</param>
    /// <exception cref="TapeException">If the call failed, as <see cref="SetInt"/>.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void SetWideDecimal(int field, long raw) =>
        Check(TapeNative.Import.SetWideDecimal(_handle, field, raw));

    /// <summary>
    /// Sets a decimal field of the open record from a double, rounded as QD rounds it: a <c>WIDE_DECIMAL</c> field
    /// gets <c>WideDecimal.composeWide</c>, a <c>DECIMAL</c> field gets <c>Decimal.compose</c>, NaN and the infinities
    /// included.
    /// </summary>
    /// <param name="field">The number of the field for this writer (<see cref="FindField"/>).</param>
    /// <param name="value">The value.</param>
    /// <exception cref="TapeException">If the call failed, as <see cref="SetInt"/>.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void SetDouble(int field, double value) =>
        Check(TapeNative.Import.SetDouble(_handle, field, value));

    /// <summary>
    /// Sets a string field of the open record: a <c>UTF_CHAR_ARRAY</c> field (any string), a <c>UTF_CHAR</c> field
    /// (one char, or the empty string for 0) or a <c>SHORT_STRING</c> field (up to 4 chars from U+0000 to U+00FF, the
    /// U+0000 chars skipped).
    /// <para>
    /// <c>null</c> is the null string of QD for a <c>UTF_CHAR_ARRAY</c> field, the value of a field that is not set,
    /// and the empty string for the others.
    /// </para>
    /// </summary>
    /// <param name="field">The number of the field for this writer (<see cref="FindField"/>).</param>
    /// <param name="value">The string, or <c>null</c>.</param>
    /// <exception cref="TapeException">If the call failed, as <see cref="SetInt"/>.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public unsafe void SetString(int field, string? value)
    {
        if (value == null)
        {
            Check(TapeNative.Import.SetString(_handle, field, null, 0));
            return;
        }

        var length = Encode(value);
        fixed (byte* bytes = _bytes)
        {
            Check(TapeNative.Import.SetString(_handle, field, bytes, length));
        }
    }

    /// <summary>
    /// Ends the open record and writes it, or, when a call inside it failed, drops it and throws the first of those
    /// errors. Either way no record is open after the call.
    /// </summary>
    /// <exception cref="TapeException">If the record failed, no record is open or the writer is closed
    /// (<see cref="TapeErrorCode.InvalidState"/>), or an error of the file.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void EndRecord() =>
        Check(TapeNative.Import.EndRecord(_handle));

    /// <summary>
    /// Writes a record: <see cref="BeginRecord"/>, <paramref name="set"/> for its fields, then <see cref="EndRecord"/>,
    /// so no record stays open after the call.
    /// <para>
    /// When <paramref name="set"/> throws, the record is not written, and the exception of <paramref name="set"/> is
    /// thrown; <see cref="LastError"/> is then the error of the call that fails the record
    /// (<see cref="TapeErrorCode.InvalidArgument"/>).
    /// </para>
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="symbol">The symbol.</param>
    /// <param name="set">Sets the fields of the record with the setters of this writer.</param>
    /// <param name="eventFlags">The event flags (<see cref="Events.EventFlags"/>).</param>
    /// <param name="timeMillis">The time of the event in milliseconds since the epoch, 0 for none.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> or <paramref name="set"/> is
    /// <c>null</c>.</exception>
    /// <exception cref="TapeException">If a call of the writer failed.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void WriteRecord(
        TapeRecord record,
        string symbol,
        Action<TapeWriter> set,
        int eventFlags = 0,
        long timeMillis = 0)
    {
        if (set == null)
        {
            throw new ArgumentNullException(nameof(set));
        }

        BeginRecord(record, symbol, eventFlags, timeMillis);
        try
        {
            set(this);
        }
        catch
        {
            // A setter of a field out of range fails the record, so that its end drops it: the record is not written
            // with only a part of its fields.
            if (!_handle.IsClosed)
            {
                _ = TapeNative.Import.SetInt(_handle, -1, 0);
                _ = TapeNative.Import.EndRecord(_handle);
            }

            throw;
        }

        EndRecord();
    }

    /// <summary>
    /// Ends a batch of records, as the end of one <c>PublishEvents</c> call in QD: the heartbeats and the messages of
    /// the tape follow the batches, so the same records in the same batches make the same tape. A batch also ends by
    /// itself once a message of the tape has 8000 bytes; a batch without records writes nothing.
    /// </summary>
    /// <exception cref="TapeException">If the call failed: a record open or a closed writer
    /// (<see cref="TapeErrorCode.InvalidState"/>), or an error of the file.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public void EndBatch() =>
        Check(TapeNative.Import.EndBatch(_handle));

    /// <summary>
    /// Writes a batch of records and ends the batch: the same as <see cref="BeginRecord"/>, a setter for each value
    /// and <see cref="EndRecord"/> for each record, then <see cref="EndBatch"/>.
    /// <para>
    /// A record that fails is not written and the next ones are. The exception then has the outcome of each record
    /// (<see cref="TapeException.RecordErrors"/>); its kind and message are those of the first record that failed, of
    /// the call as a whole (a record open, a closed writer) or of the file.
    /// </para>
    /// </summary>
    /// <param name="records">The records.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="records"/> or one of them is <c>null</c>.</exception>
    /// <exception cref="TapeException">If a record or the call failed.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public unsafe void WriteBatch(IReadOnlyList<TapeBatchRecord> records)
    {
        if (records == null)
        {
            throw new ArgumentNullException(nameof(records));
        }

        var count = records.Count;
        var valueCount = 0;
        var byteCount = 0;
        for (var i = 0; i < count; i++)
        {
            var record = records[i] ?? throw new ArgumentNullException(nameof(records), "A record is null.");
            byteCount += Utf8.GetByteCount(record.Symbol);
            foreach (var value in record.Values)
            {
                if (value.Text != null)
                {
                    byteCount += Utf8.GetByteCount(value.Text);
                }
            }

            valueCount += record.Values.Count;
        }

        Grow(ref _records, count);
        Grow(ref _values, valueCount);
        Grow(ref _codes, count);
        Grow(ref _batchBytes, byteCount + 1);
        Array.Clear(_codes, 0, count);

        int result;
        fixed (TapeNative.RecordNative* recordsPtr = _records)
        {
            fixed (TapeNative.ValueNative* valuesPtr = _values)
            {
                fixed (int* codesPtr = _codes)
                {
                    fixed (byte* bytesPtr = _batchBytes)
                    {
                        var valueIndex = 0;
                        var byteIndex = 0;
                        for (var i = 0; i < count; i++)
                        {
                            var record = records[i];
                            var symbol = record.Symbol;
                            var symbolLength = Utf8.GetBytes(symbol, 0, symbol.Length, _batchBytes, byteIndex);
                            var symbolPtr = bytesPtr + byteIndex;
                            byteIndex += symbolLength;
                            var values = record.Values;
                            var first = valueIndex;
                            foreach (var value in values)
                            {
                                if (value.Text != null)
                                {
                                    // A non-null pointer even for the empty string: null is the null string of QD.
                                    var length = Utf8.GetBytes(value.Text, 0, value.Text.Length, _batchBytes, byteIndex);
                                    valuesPtr[valueIndex] = new TapeNative.ValueNative
                                    {
                                        Value = length,
                                        String = (nint)(bytesPtr + byteIndex),
                                    };
                                    byteIndex += length;
                                }
                                else
                                {
                                    valuesPtr[valueIndex] =
                                        new TapeNative.ValueNative { Value = value.Number, String = 0 };
                                }

                                valueIndex++;
                            }

                            recordsPtr[i] = new TapeNative.RecordNative
                            {
                                StructSize = sizeof(TapeNative.RecordNative),
                                Record = record.Record.Index,
                                Symbol = (nint)symbolPtr,
                                SymbolLength = symbolLength,
                                EventFlags = record.EventFlags,
                                TimeMillis = record.TimeMillis,
                                ValueCount = values.Count,
                                Values = values.Count == 0 ? 0 : (nint)(valuesPtr + first),
                            };
                        }

                        result = TapeNative.Import.WriteBatch(
                            _handle,
                            count == 0 ? null : recordsPtr,
                            count,
                            count == 0 ? null : codesPtr,
                            out _);
                    }
                }
            }
        }

        if (result == TapeNative.Success)
        {
            return;
        }

        var error = GetError();
        var recordErrors = new TapeErrorCode?[count];
        for (var i = 0; i < count; i++)
        {
            recordErrors[i] = _codes[i] == 0 ? null : (TapeErrorCode)_codes[i];
        }

        throw new TapeException(error.Code, error.Message, recordErrors);
    }

    /// <summary>
    /// Closes the writer: ends the batch, writes what is not written yet and the end of the tape, waits for the thread
    /// of the writer and closes the file.
    /// <para>
    /// An open record is not written (<see cref="TapeCloseOutcome.RecordDiscarded"/>). A closed writer fails the calls
    /// that write; <see cref="FindField"/>, <see cref="FindFields"/> and <see cref="LastError"/> still work, and a
    /// second close returns the outcome of the first one.
    /// </para>
    /// </summary>
    /// <returns>The outcome of the close.</returns>
    /// <exception cref="TapeException">If the file could not be written, now or before.</exception>
    /// <exception cref="ObjectDisposedException">If the writer is disposed.</exception>
    public TapeCloseOutcome Close()
    {
        var result = TapeNative.Import.Close(_handle);
        switch (result)
        {
            case TapeNative.Success:
                return TapeCloseOutcome.Written;
            case TapeNative.RecordDiscarded:
                return TapeCloseOutcome.RecordDiscarded;
            default:
                throw GetError();
        }
    }

    /// <summary>
    /// Releases the writer, closing it first when it is open: an error of that close is lost, so call
    /// <see cref="Close"/> before to get it.
    /// </summary>
    public void Dispose() =>
        _handle.Dispose();

    /// <summary>
    /// Opens a writer after checking the feature with the given feature check.
    /// </summary>
    /// <param name="address">The address of the tape.</param>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns>The writer.</returns>
    internal static unsafe TapeWriter Open(string address, FeatureNative features)
    {
        if (address == null)
        {
            throw new ArgumentNullException(nameof(address));
        }

        TapeNative.Require(features);
        var addressPtr = GlossaryNative.ToUtf8(address, nameof(address));
        try
        {
            var message = stackalloc byte[TapeNative.MessageSize];
            message[0] = 0;
            var result = TapeNative.Import.Open(addressPtr, message, TapeNative.MessageSize, out var writer);
            if (result == TapeNative.Success && writer != 0)
            {
                return new TapeWriter(new TapeWriterHandle(writer));
            }

            throw new TapeException(TapeErrorCode.Open, ReadMessage(message));
        }
        finally
        {
            GlossaryNative.FreeUtf8(addressPtr);
        }
    }

    // The message of the native code may quote the address with its credentials: they are masked.
    private static unsafe string ReadMessage(byte* message)
    {
        var length = 0;
        while (length < TapeNative.MessageSize && message[length] != 0)
        {
            length++;
        }

        return Credentials.Hide(Utf8.GetString(message, length))!;
    }

    private static void Grow<T>(ref T[] array, int size)
    {
        if (array.Length < size)
        {
            array = new T[Math.Max(size, array.Length * 2)];
        }
    }

    private unsafe TapeException GetError()
    {
        var message = stackalloc byte[TapeNative.MessageSize];
        message[0] = 0;
        if (TapeNative.Import.GetError(_handle, message, TapeNative.MessageSize, out var code) != TapeNative.Success)
        {
            return new TapeException(TapeErrorCode.Unknown, "The error of the tape writer is lost.");
        }

        return new TapeException((TapeErrorCode)code, ReadMessage(message));
    }

    private void Check(int result)
    {
        if (result != TapeNative.Success)
        {
            throw GetError();
        }
    }

    private int Encode(string value)
    {
        if (Utf8.GetMaxByteCount(value.Length) > _bytes.Length)
        {
            Grow(ref _bytes, Utf8.GetByteCount(value));
        }

        return Utf8.GetBytes(value, 0, value.Length, _bytes, 0);
    }
}
