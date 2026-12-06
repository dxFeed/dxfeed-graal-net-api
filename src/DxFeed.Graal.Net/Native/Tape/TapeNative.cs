// <copyright file="TapeNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Tape;

/// <summary>
/// The tape writer of the Graal Native SDK (<c>dxfg_v4_tape.h</c>): QD tapes written by the C++ code of the library,
/// without an isolate. Its functions take no isolate thread and run no Java code. They are experimental, so the API
/// calls them only when the library has the feature <see cref="FeatureNative.TapeWriter"/> and the advanced revision
/// of this API.
/// </summary>
internal static class TapeNative
{
    /// <summary>
    /// The first version of the Graal Native SDK with the tape writer.
    /// </summary>
    public const string SinceVersion = "3.20.0";

    /// <summary>
    /// The result of a function on success (<c>DXFG_EXECUTE_SUCCESSFULLY</c>).
    /// </summary>
    public const int Success = 0;

    /// <summary>
    /// The result of <c>dxfg_v4_tape_writer_close</c> when a record was open (<c>DXFG_V4_TAPE_RECORD_DISCARDED</c>).
    /// </summary>
    public const int RecordDiscarded = 1;

    /// <summary>
    /// The size of the buffers for the messages of the errors of the writer, in bytes.
    /// </summary>
    public const int MessageSize = 4096;

    /// <summary>
    /// Throws when the library has no tape writer, or when its experimental functions do not match this API.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <exception cref="NotSupportedException">If the library cannot write tapes for this API.</exception>
    public static void Require(FeatureNative features) =>
        features.RequireExperimental(FeatureNative.TapeWriter, SinceVersion);

    /// <summary>
    /// Returns whether the library has the tape writer and its experimental functions match this API.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns><c>true</c> if the tape writer may be used.</returns>
    public static bool IsAvailable(FeatureNative features)
    {
        if (!features.IsExperimentalSupported(FeatureNative.TapeWriter))
        {
            return false;
        }

        try
        {
            return Import.IsAvailable(out var available) == Success && available != 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// Reads a NUL-terminated string of the library that stays valid while the library is loaded.
    /// </summary>
    /// <param name="result">The result of the function that returned the string.</param>
    /// <param name="value">The pointer to the string.</param>
    /// <returns>The string, or <c>null</c> when the function failed.</returns>
    public static string? StaticString(int result, nint value) =>
        result == Success && value != 0 ? Utf8StringMarshaler.PtrToStringUTF8(value) : null;

    /// <summary>
    /// A value of a field in a record of <c>dxfg_v4_tape_writer_write_batch</c> (<c>dxfg_v4_tape_value_t</c>).
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ValueNative
    {
        /// <summary>The number, or the length of <see cref="String"/> in bytes.</summary>
        public long Value;

        /// <summary>The UTF-8 bytes of the string, or <c>0</c> for a number.</summary>
        public nint String;
    }

    /// <summary>
    /// A record of <c>dxfg_v4_tape_writer_write_batch</c> (<c>dxfg_v4_tape_record_t</c>, 56 bytes on 64-bit platforms).
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct RecordNative
    {
        /// <summary>The size of the struct in bytes.</summary>
        public int StructSize;

        /// <summary>The number of the record.</summary>
        public int Record;

        /// <summary>The UTF-8 bytes of the symbol.</summary>
        public nint Symbol;

        /// <summary>The length of the symbol in bytes.</summary>
        public int SymbolLength;

        /// <summary>The event flags.</summary>
        public int EventFlags;

        /// <summary>The time of the event in milliseconds since the epoch, 0 for none.</summary>
        public long TimeMillis;

        /// <summary>Reserved: 0.</summary>
        public long InstrumentId;

        /// <summary>Reserved: 0.</summary>
        public int Flags;

        /// <summary>The number of the values.</summary>
        public int ValueCount;

        /// <summary>The values of the fields from 0, or <c>0</c> without values.</summary>
        public nint Values;
    }

    /// <summary>
    /// The functions of <c>dxfg_v4_tape.h</c>. The arguments are blittable, so a call needs no marshalling but the
    /// reference count of the writer handle.
    /// </summary>
    public static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_is_available")]
        public static extern int IsAvailable(out int available);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_get_qd_version")]
        public static extern int GetQdVersion(out nint version);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_get_record_count")]
        public static extern int GetRecordCount(out int count);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_get_record_name")]
        public static extern int GetRecordName(int record, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_get_field_count")]
        public static extern int GetFieldCount(int record, out int count);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_get_field_name")]
        public static extern int GetFieldName(int record, int field, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_get_field_serial_type")]
        public static extern int GetFieldSerialType(int record, int field, out int serialType);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_find_record")]
        public static extern int FindRecord(nint name, out int record);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_open")]
        public static extern unsafe int Open(nint address, byte* error, int errorSize, out nint writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_close")]
        public static extern int Close(TapeWriterHandle writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_release")]
        public static extern int Release(nint writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_get_error")]
        public static extern unsafe int GetError(TapeWriterHandle writer, byte* message, int messageSize, out int code);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_find_field")]
        public static extern int FindField(TapeWriterHandle writer, int record, nint name, out int field);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_find_fields")]
        public static extern unsafe int FindFields(
            TapeWriterHandle writer,
            int record,
            nint* names,
            int count,
            int* fields);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_begin_record")]
        public static extern unsafe int BeginRecord(
            TapeWriterHandle writer,
            int record,
            byte* symbol,
            int symbolLength,
            int eventFlags,
            long timeMillis);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_set_int")]
        public static extern int SetInt(TapeWriterHandle writer, int field, int value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_set_long")]
        public static extern int SetLong(TapeWriterHandle writer, int field, long value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_set_wide_decimal")]
        public static extern int SetWideDecimal(TapeWriterHandle writer, int field, long raw);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_set_double")]
        public static extern int SetDouble(TapeWriterHandle writer, int field, double value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_set_string")]
        public static extern unsafe int SetString(TapeWriterHandle writer, int field, byte* value, int length);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_end_record")]
        public static extern int EndRecord(TapeWriterHandle writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_end_batch")]
        public static extern int EndBatch(TapeWriterHandle writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tape_writer_write_batch")]
        public static extern unsafe int WriteBatch(
            TapeWriterHandle writer,
            RecordNative* records,
            int count,
            int* errors,
            out int failedCount);
    }
}
