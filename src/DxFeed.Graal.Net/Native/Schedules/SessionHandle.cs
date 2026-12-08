// <copyright file="SessionHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Schedules;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Schedules;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class SessionHandle : JavaHandle
{
    public SessionHandle()
    {
    }

    public SessionHandle(IntPtr handle)
        : base(handle)
    {
    }

    public DayHandle GetDay() =>
        SafeCall(Import.GetDay(CurrentThread, this, out var result), result);

    public SessionType GetSessionType() =>
        SafeCall(Import.GetType(CurrentThread, this, out var result), result);

    public bool IsTrading() =>
        SafeCall(Import.IsTrading(CurrentThread, this, out var result), result) != 0;

    public bool IsEmpty() =>
        SafeCall(Import.IsEmpty(CurrentThread, this, out var result), result) != 0;

    public long GetStartTime() =>
        SafeCall(Import.GetStartTime(CurrentThread, this, out var result), result);

    public long GetEndTime() =>
        SafeCall(Import.GetEndTime(CurrentThread, this, out var result), result);

    public bool ContainsTime(long time) =>
        SafeCall(Import.ContainsTime(CurrentThread, this, time, out var result), result) != 0;

    public SessionHandle? FindPrevSession(SessionFilterHandle filter) =>
        SafeCall(Import.FindPrevSession(CurrentThread, this, filter, out var result), result);

    public SessionHandle? FindNextSession(SessionFilterHandle filter) =>
        SafeCall(Import.FindNextSession(CurrentThread, this, filter, out var result), result);

    public int HashCode() =>
        SafeCall(Import.HashCode(CurrentThread, this, out var result), result);

    public bool CheckEquals(SessionHandle other) =>
        SafeCall(Import.NativeEquals(CurrentThread, this, other, out var result), result) != 0;

    public new string ToString() =>
        SafeCall(Import.ToString(CurrentThread, this, out var result), result);

    protected override void Release() =>
        SafeCall(Import.ReleaseSession(CurrentThread, handle));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_getDay")]
        public static extern int GetDay(nint thread, SessionHandle session, out DayHandle day);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_getType")]
        public static extern int GetType(nint thread, SessionHandle session, out SessionType type);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_isTrading")]
        public static extern int IsTrading(nint thread, SessionHandle session, out int trading);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_isEmpty")]
        public static extern int IsEmpty(nint thread, SessionHandle session, out int empty);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_getStartTime")]
        public static extern int GetStartTime(nint thread, SessionHandle session, out long startTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_getEndTime")]
        public static extern int GetEndTime(nint thread, SessionHandle session, out long endTime);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_containsTime")]
        public static extern int ContainsTime(nint thread, SessionHandle session, long time, out int contains);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_findPrevSession")]
        public static extern int FindPrevSession(
            nint thread,
            SessionHandle session,
            SessionFilterHandle filter,
            out SessionHandle? prevSession);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_findNextSession")]
        public static extern int FindNextSession(
            nint thread,
            SessionHandle session,
            SessionFilterHandle filter,
            out SessionHandle? nextSession);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_hashCode")]
        public static extern int HashCode(nint thread, SessionHandle session, out int hashCode);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_equals")]
        public static extern int NativeEquals(nint thread, SessionHandle obj, SessionHandle other, out int equal);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_Session_toString")]
        public static extern int ToString(
            nint thread,
            SessionHandle session,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string value);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Session_release")]
        public static extern int ReleaseSession(
            nint thread,
            nint handle);
    }
}
