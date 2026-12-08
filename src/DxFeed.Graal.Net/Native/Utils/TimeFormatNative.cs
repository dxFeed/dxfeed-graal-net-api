// <copyright file="TimeFormatNative.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Utils;

internal sealed class TimeFormatNative : JavaHandle
{
    internal static TimeFormatNative Default() =>
        ErrorCheck.SafeCall(Import.TimeFormatDefault(CurrentThread, out var result), result);

    internal static TimeFormatNative GMT() =>
        ErrorCheck.SafeCall(Import.TimeFormatGMT(CurrentThread, out var result), result);

    internal static TimeFormatNative WithTimeZone(string timeZoneId)
    {
        var nativeTimeZone = TimeZoneNative.Create(timeZoneId);
        return ErrorCheck.SafeCall(
            Import.TimeFormatWithTimeZone(CurrentThread, nativeTimeZone, out var result), result);
    }

    internal TimeFormatNative WithMillis() =>
        ErrorCheck.SafeCall(Import.TimeFormatWithMillis(CurrentThread, this, out var result), result);

    internal TimeFormatNative AsFullIso() =>
        ErrorCheck.SafeCall(Import.TimeFormatAsFullIso(CurrentThread, this, out var result), result);

    internal DateTimeOffset Parse(string value)
    {
        var millis = ErrorCheck.SafeCall(Import.Parse(CurrentThread, this, value, out var result), result);
        return DateTimeOffset.FromUnixTimeMilliseconds(millis);
    }

    internal string Format(long value)
    {
        return ErrorCheck.SafeCall(Import.Format(CurrentThread, this, value, out var result), result);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_DEFAULT")]
        public static extern int TimeFormatDefault(nint thread, out TimeFormatNative timeFormat);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_GMT")]
        public static extern int TimeFormatGMT(nint thread, out TimeFormatNative timeFormat);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_getInstance")]
        public static extern int TimeFormatWithTimeZone(
            nint thread,
            TimeZoneNative timeZone,
            out TimeFormatNative timeFormat);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_withMillis")]
        public static extern int TimeFormatWithMillis(
            nint thread,
            TimeFormatNative timeFormat,
            out TimeFormatNative formatWithMillis);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_asFullIso")]
        public static extern int TimeFormatAsFullIso(
            nint thread,
            TimeFormatNative timeFormat,
            out TimeFormatNative fullIsoFormat);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            BestFitMapping = false,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_parse")]
        public static extern int Parse(
            nint thread,
            TimeFormatNative handle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string key,
            out long time);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            BestFitMapping = false,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeFormat_format")]
        public static extern int Format(
            nint thread,
            TimeFormatNative handle,
            long value,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string formatted);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeZone_getDefault")]
        public static extern int TimeZoneDefault(nint thread, out TimeZoneNative timeZone);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            BestFitMapping = false,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimeZone_getTimeZone")]
        public static extern int TimeZoneWithID(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string key,
            out TimeZoneNative timeZone);
    }

    private sealed class TimeZoneNative : JavaHandle
    {
        internal static TimeZoneNative Default()
        {
            return ErrorCheck.SafeCall(Import.TimeZoneDefault(CurrentThread, out var result), result);
        }

        internal static TimeZoneNative Create(string timeZoneId)
        {
            return ErrorCheck.SafeCall(Import.TimeZoneWithID(CurrentThread, timeZoneId, out var result), result);
        }
    }
}
