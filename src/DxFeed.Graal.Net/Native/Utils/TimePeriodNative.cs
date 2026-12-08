// <copyright file="TimePeriodNative.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Utils;

internal sealed class TimePeriodNative : JavaHandle
{
    internal static TimePeriodNative Zero() => ErrorCheck.SafeCall(Import.Zero(CurrentThread, out var result), result);

    internal static TimePeriodNative Unlimited() =>
        ErrorCheck.SafeCall(Import.Unlimited(CurrentThread, out var result), result);

    internal static TimePeriodNative ValueOf(long value) =>
        ErrorCheck.SafeCall(Import.ValueOf(CurrentThread, value, out var result), result);

    internal static TimePeriodNative ValueOf(string value) =>
        ErrorCheck.SafeCall(Import.ValueOf(CurrentThread, value, out var result), result);

    internal long GetTime() => ErrorCheck.SafeCall(Import.GetTime(CurrentThread, this, out var result), result);

    internal int GetSeconds() => ErrorCheck.SafeCall(Import.GetSeconds(CurrentThread, this, out var result), result);

    internal long GetNanos() => ErrorCheck.SafeCall(Import.GetNanos(CurrentThread, this, out var result), result);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_ZERO")]
        public static extern int Zero(nint thread, out TimePeriodNative timePeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_UNLIMITED")]
        public static extern int Unlimited(nint thread, out TimePeriodNative timePeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_valueOf")]
        public static extern int ValueOf(nint thread, long value, out TimePeriodNative timePeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            BestFitMapping = false,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_valueOfString")]
        public static extern int ValueOf(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string value,
            out TimePeriodNative timePeriod);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_getTime")]
        public static extern int GetTime(
            nint thread,
            TimePeriodNative handle,
            out long time);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_getSeconds")]
        public static extern int GetSeconds(
            nint thread,
            TimePeriodNative handle,
            out int seconds);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_TimePeriod_getNanos")]
        public static extern int GetNanos(
            nint thread,
            TimePeriodNative handle,
            out long nanos);
    }
}
