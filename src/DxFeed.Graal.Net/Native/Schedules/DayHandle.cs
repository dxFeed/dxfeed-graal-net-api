// <copyright file="DayHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Schedules;

internal sealed class DayHandle : JavaHandle
{
    public int GetDayId() =>
        SafeCall(Import.GetDayId(CurrentThread, this, out var result), result);

    public int GetYearMonthDay() =>
        SafeCall(Import.GetYearMonthDay(CurrentThread, this, out var result), result);

    public int GetYear() =>
        SafeCall(Import.GetYear(CurrentThread, this, out var result), result);

    public int GetMonthOfYear() =>
        SafeCall(Import.GetMonthOfYear(CurrentThread, this, out var result), result);

    public int GetDayOfMonth() =>
        SafeCall(Import.GetDayOfMonth(CurrentThread, this, out var result), result);

    public int GetDayOfWeek() =>
        SafeCall(Import.GetDayOfWeek(CurrentThread, this, out var result), result);

    public bool IsHoliday() =>
        SafeCall(Import.IsHoliday(CurrentThread, this, out var result), result) != 0;

    public bool IsShortDay() =>
        SafeCall(Import.IsShortDay(CurrentThread, this, out var result), result) != 0;

    public bool IsTrading() =>
        SafeCall(Import.IsTrading(CurrentThread, this, out var result), result) != 0;

    public long GetStartTime() =>
        SafeCall(Import.GetStartTime(CurrentThread, this, out var result), result);

    public long GetEndTime() =>
        SafeCall(Import.GetEndTime(CurrentThread, this, out var result), result);

    public long GetResetTime() =>
        SafeCall(Import.GetResetTime(CurrentThread, this, out var result), result);

    public bool ContainsTime(long time) =>
        SafeCall(Import.ContainsTime(CurrentThread, this, time, out var result), result) != 0;

    public unsafe List<SessionHandle> GetSessions()
    {
        SafeCall(Import.GetSessions(CurrentThread, this, out var ptr));
        var handles = new List<SessionHandle>();
        for (var i = 0; i < ptr->Size; i++)
        {
            handles.Add(new SessionHandle((IntPtr)ptr->Elements[i]));
        }

        SafeCall(Import.ReleaseSessionList(CurrentThread, (nint)ptr));

        return handles;
    }

    public SessionHandle GetSessionByTime(long time) =>
        SafeCall(Import.GetSessionByTime(CurrentThread, this, time, out var result), result);

    public SessionHandle? FindFirstSession(SessionFilterHandle filter) =>
        SafeCall(Import.FindFirstSession(CurrentThread, this, filter, out var result), result);

    public SessionHandle? FindLastSession(SessionFilterHandle filter) =>
        SafeCall(Import.FindLastSession(CurrentThread, this, filter, out var result), result);

    public DayHandle? FindPrevDay(DayFilterHandle dayFilter) =>
        SafeCall(Import.FindPrevDay(CurrentThread, this, dayFilter, out var result), result);

    public DayHandle? FindNextDay(DayFilterHandle dayFilter) =>
        SafeCall(Import.FindNextDay(CurrentThread, this, dayFilter, out var result), result);

    public int HashCode() =>
        SafeCall(Import.HashCode(CurrentThread, this, out var result), result);

    public bool CheckEquals(DayHandle other) =>
        SafeCall(Import.NativeEquals(CurrentThread, this, other, out var result), result) != 0;

    public override string ToString() =>
        SafeCall(Import.ToString(CurrentThread, this, out var result), result);

    protected override void Release() =>
        SafeCall(Import.ReleaseDay(CurrentThread, handle));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getDayId")]
        public static extern int GetDayId(nint thread, DayHandle day, out int dayId);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getYearMonthDay")]
        public static extern int GetYearMonthDay(nint thread, DayHandle day, out int yearMonthDay);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getYear")]
        public static extern int GetYear(nint thread, DayHandle day, out int year);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getMonthOfYear")]
        public static extern int GetMonthOfYear(nint thread, DayHandle day, out int monthOfYear);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getDayOfMonth")]
        public static extern int GetDayOfMonth(nint thread, DayHandle day, out int dayOfMonth);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getDayOfWeek")]
        public static extern int GetDayOfWeek(nint thread, DayHandle day, out int dayOfWeek);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_isHoliday")]
        public static extern int IsHoliday(nint thread, DayHandle day, out int holiday);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_isShortDay")]
        public static extern int IsShortDay(nint thread, DayHandle day, out int shortDay);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_isTrading")]
        public static extern int IsTrading(nint thread, DayHandle day, out int trading);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getStartTime")]
        public static extern int GetStartTime(nint thread, DayHandle day, out long startTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getEndTime")]
        public static extern int GetEndTime(nint thread, DayHandle day, out long endTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getResetTime")]
        public static extern int GetResetTime(nint thread, DayHandle day, out long resetTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_containsTime")]
        public static extern int ContainsTime(nint thread, DayHandle day, long time, out int contains);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getSessions")]
        public static extern unsafe int GetSessions(nint thread, DayHandle day, out ListNative<IntPtr>* sessions);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_getSessionByTime")]
        public static extern int GetSessionByTime(nint thread, DayHandle day, long time, out SessionHandle session);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_findFirstSession")]
        public static extern int FindFirstSession(
            nint thread,
            DayHandle day,
            SessionFilterHandle filter,
            out SessionHandle? session);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_findLastSession")]
        public static extern int FindLastSession(
            nint thread,
            DayHandle day,
            SessionFilterHandle filter,
            out SessionHandle? session);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_findPrevDay")]
        public static extern int FindPrevDay(
            nint thread,
            DayHandle day,
            DayFilterHandle dayFilter,
            out DayHandle? prevDay);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_findNextDay")]
        public static extern int FindNextDay(
            nint thread,
            DayHandle day,
            DayFilterHandle dayFilter,
            out DayHandle? nextDay);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_hashCode")]
        public static extern int HashCode(nint thread, DayHandle day, out int hashCode);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_equals")]
        public static extern int NativeEquals(nint thread, DayHandle day, DayHandle otherDay, out int equal);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_Day_toString")]
        public static extern int ToString(
            nint thread,
            DayHandle day,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_session_list_wrapper_release")]
        public static extern int ReleaseSessionList(
            nint thread,
            nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Day_release")]
        public static extern int ReleaseDay(
            nint thread,
            nint handle);
    }
}
