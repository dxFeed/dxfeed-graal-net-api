// <copyright file="TapeNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using System.Threading;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Tape;

/// <summary>
/// The QTP writer of the Graal Native SDK (<c>dxfg_v4_qtp_writer.h</c>), which this API uses for QD tapes: they are
/// written by the C++ code of the library, without an isolate. Its functions take no isolate thread and run no Java
/// code. They are experimental, so the API calls them only when the library has them, the feature
/// <see cref="FeatureNative.TapeWriter"/> and the advanced revision of this API.
/// </summary>
internal static class TapeNative
{
    /// <summary>
    /// The first version of the Graal Native SDK with these functions. The version 3.20.0 has the same feature and
    /// advanced revision, but only the <c>dxfg_v4_tape_</c> functions, which 3.21.0 deprecates.
    /// </summary>
    public const string SinceVersion = "3.21.0";

    /// <summary>
    /// The result of a function on success (<c>DXFG_EXECUTE_SUCCESSFULLY</c>).
    /// </summary>
    public const int Success = 0;

    /// <summary>
    /// The result of <c>dxfg_v4_qtp_writer_close</c> when a record was open (<c>DXFG_V4_QTP_RECORD_DISCARDED</c>).
    /// </summary>
    public const int RecordDiscarded = 1;

    /// <summary>
    /// The size of the buffers for the messages of the errors of the writer, in bytes.
    /// </summary>
    public const int MessageSize = 4096;

    // The answer of the library, which does not change while the process runs.
    private static readonly Lazy<bool> LibraryHasWriter =
        new(() => HasWriter(AskLibrary), LazyThreadSafetyMode.PublicationOnly);

    /// <summary>
    /// Throws when the library has no tape writer, or when its experimental functions do not match this API.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <exception cref="NotSupportedException">If the library cannot write tapes for this API.</exception>
    public static void Require(FeatureNative features) =>
        Require(features, static () => LibraryHasWriter.Value);

    /// <summary>
    /// Returns whether the library has the tape writer and its experimental functions match this API.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns><c>true</c> if the tape writer may be used.</returns>
    public static bool IsAvailable(FeatureNative features) =>
        IsAvailable(features, static () => LibraryHasWriter.Value);

    /// <summary>
    /// Reads a NUL-terminated string of the library that stays valid while the library is loaded.
    /// </summary>
    /// <param name="result">The result of the function that returned the string.</param>
    /// <param name="value">The pointer to the string.</param>
    /// <returns>The string, or <c>null</c> when the function failed.</returns>
    public static string? StaticString(int result, nint value) =>
        result == Success && value != 0 ? Utf8StringMarshaler.PtrToStringUTF8(value) : null;

    /// <summary>
    /// Throws as <see cref="Require(FeatureNative)"/> does, with the given probe of the writer.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <param name="probe">Calls <c>dxfg_v4_qtp_is_available</c>; its <see cref="EntryPointNotFoundException"/> means
    /// a library without the writer.</param>
    /// <exception cref="NotSupportedException">If the library cannot write tapes for this API.</exception>
    internal static void Require(FeatureNative features, Func<bool> probe)
    {
        features.RequireExperimental(FeatureNative.TapeWriter, SinceVersion);
        if (!HasWriter(probe))
        {
            throw FeatureNative.NotSupported(FeatureNative.TapeWriter, SinceVersion);
        }
    }

    /// <summary>
    /// Returns what <see cref="IsAvailable(FeatureNative)"/> does, with the given probe of the writer.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <param name="probe">Calls <c>dxfg_v4_qtp_is_available</c>; its <see cref="EntryPointNotFoundException"/> means
    /// a library without the writer.</param>
    /// <returns><c>true</c> if the tape writer may be used.</returns>
    internal static bool IsAvailable(FeatureNative features, Func<bool> probe) =>
        features.IsExperimentalSupported(FeatureNative.TapeWriter) && HasWriter(probe);

    private static bool HasWriter(Func<bool> probe)
    {
        try
        {
            return probe();
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static bool AskLibrary() =>
        Import.IsAvailable(out var available) == Success && available != 0;

    /// <summary>
    /// A value of a field in a record of <c>dxfg_v4_qtp_writer_write_batch</c> (<c>dxfg_v4_qtp_value_t</c>).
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
    /// A record of <c>dxfg_v4_qtp_writer_write_batch</c> (<c>dxfg_v4_qtp_record_t</c>, 56 bytes on 64-bit platforms).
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
    /// The functions of <c>dxfg_v4_qtp_writer.h</c>. The arguments are blittable, so a call needs no marshalling
    /// but the reference count of the writer handle.
    /// </summary>
    public static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_is_available")]
        public static extern int IsAvailable(out int available);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_get_qd_version")]
        public static extern int GetQdVersion(out nint version);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_get_record_count")]
        public static extern int GetRecordCount(out int count);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_get_record_name")]
        public static extern int GetRecordName(int record, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_get_field_count")]
        public static extern int GetFieldCount(int record, out int count);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_get_field_name")]
        public static extern int GetFieldName(int record, int field, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_get_field_serial_type")]
        public static extern int GetFieldSerialType(int record, int field, out int serialType);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_find_record")]
        public static extern int FindRecord(nint name, out int record);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_open")]
        public static extern unsafe int Open(nint address, byte* error, int errorSize, out nint writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_close")]
        public static extern int Close(TapeWriterHandle writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_release")]
        public static extern int Release(nint writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_get_error")]
        public static extern unsafe int GetError(TapeWriterHandle writer, byte* message, int messageSize, out int code);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_find_field")]
        public static extern int FindField(TapeWriterHandle writer, int record, nint name, out int field);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_find_fields")]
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
            EntryPoint = "dxfg_v4_qtp_writer_begin_record")]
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
            EntryPoint = "dxfg_v4_qtp_writer_set_int")]
        public static extern int SetInt(TapeWriterHandle writer, int field, int value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_set_long")]
        public static extern int SetLong(TapeWriterHandle writer, int field, long value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_set_wide_decimal")]
        public static extern int SetWideDecimal(TapeWriterHandle writer, int field, long raw);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_set_double")]
        public static extern int SetDouble(TapeWriterHandle writer, int field, double value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_set_string")]
        public static extern unsafe int SetString(TapeWriterHandle writer, int field, byte* value, int length);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_end_record")]
        public static extern int EndRecord(TapeWriterHandle writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_end_batch")]
        public static extern int EndBatch(TapeWriterHandle writer);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_qtp_writer_write_batch")]
        public static extern unsafe int WriteBatch(
            TapeWriterHandle writer,
            RecordNative* records,
            int count,
            int* errors,
            out int failedCount);
    }
}
