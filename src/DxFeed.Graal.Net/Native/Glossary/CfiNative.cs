// <copyright file="CfiNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.Glossary.GlossaryNative;

namespace DxFeed.Graal.Net.Native.Glossary;

/// <summary>
/// The <c>dxfg_v4_CFI_</c>, <c>dxfg_v4_CFI_Attribute_</c> and <c>dxfg_v4_CFI_Value_</c> functions.
/// </summary>
internal static class CfiNative
{
    private delegate int FlagFunc(nint thread, GlossaryHandle cfi, out int flag);

    public static GlossaryHandle Empty()
    {
        var thread = CurrentThread;
        return TakeHandle(thread, Import.Empty(thread, out var handle), handle);
    }

    public static GlossaryHandle ValueOf(string? code)
    {
        var thread = CurrentThread;
        var codePtr = ToUtf8(code, nameof(code));
        try
        {
            return TakeHandle(thread, Import.ValueOf(thread, codePtr, out var handle), handle);
        }
        finally
        {
            FreeUtf8(codePtr);
        }
    }

    public static GlossaryHandle ValueOf(int intCode)
    {
        var thread = CurrentThread;
        return TakeHandle(thread, Import.ValueOfIntCode(thread, intCode, out var handle), handle);
    }

    public static string GetCode(GlossaryHandle cfi)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.GetCode(thread, cfi, out var code), code);
    }

    public static int GetIntCode(GlossaryHandle cfi)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetIntCode(thread, cfi, out var intCode));
        return intCode;
    }

    public static char GetCategory(GlossaryHandle cfi)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetCategory(thread, cfi, out var category));
        return (char)category;
    }

    public static char GetGroup(GlossaryHandle cfi)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetGroup(thread, cfi, out var group));
        return (char)group;
    }

    public static bool IsEquity(GlossaryHandle cfi) =>
        Flag(cfi, Import.IsEquity);

    public static bool IsDebtInstrument(GlossaryHandle cfi) =>
        Flag(cfi, Import.IsDebtInstrument);

    public static bool IsEntitlement(GlossaryHandle cfi) =>
        Flag(cfi, Import.IsEntitlement);

    public static bool IsOption(GlossaryHandle cfi) =>
        Flag(cfi, Import.IsOption);

    public static bool IsFuture(GlossaryHandle cfi) =>
        Flag(cfi, Import.IsFuture);

    public static bool IsOther(GlossaryHandle cfi) =>
        Flag(cfi, Import.IsOther);

    public static unsafe List<GlossaryHandle> Decipher(GlossaryHandle cfi)
    {
        var thread = CurrentThread;
        return TakeCfiValueList(thread, Import.Decipher(thread, cfi, out var values), values);
    }

    public static string Describe(GlossaryHandle cfi)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.Describe(thread, cfi, out var description), description);
    }

    public static string GetAttributeName(GlossaryHandle attribute)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.AttributeGetName(thread, attribute, out var name), name);
    }

    public static string GetAttributeDescription(GlossaryHandle attribute)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.AttributeGetDescription(thread, attribute, out var description), description);
    }

    public static unsafe List<GlossaryHandle> GetAttributeValues(GlossaryHandle attribute)
    {
        var thread = CurrentThread;
        return TakeCfiValueList(thread, Import.AttributeGetValues(thread, attribute, out var values), values);
    }

    public static GlossaryHandle GetValueAttribute(GlossaryHandle value)
    {
        var thread = CurrentThread;
        return TakeHandle(thread, Import.ValueGetAttribute(thread, value, out var attribute), attribute);
    }

    public static char GetValueCode(GlossaryHandle value)
    {
        var thread = CurrentThread;
        Check(thread, Import.ValueGetCode(thread, value, out var code));
        return (char)code;
    }

    public static string GetValueName(GlossaryHandle value)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.ValueGetName(thread, value, out var name), name);
    }

    public static string GetValueDescription(GlossaryHandle value)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.ValueGetDescription(thread, value, out var description), description);
    }

    private static bool Flag(GlossaryHandle cfi, FlagFunc func)
    {
        var thread = CurrentThread;
        Check(thread, func(thread, cfi, out var flag));
        return flag != 0;
    }

    private static unsafe class Import
    {
        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_EMPTY")]
        public static extern int Empty(nint thread, out nint handle);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_valueOf")]
        public static extern int ValueOf(nint thread, nint code, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_valueOfIntCode")]
        public static extern int ValueOfIntCode(nint thread, int intCode, out nint handle);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_getCode")]
        public static extern int GetCode(nint thread, GlossaryHandle cfi, out nint code);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_getIntCode")]
        public static extern int GetIntCode(nint thread, GlossaryHandle cfi, out int intCode);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_getCategory")]
        public static extern int GetCategory(nint thread, GlossaryHandle cfi, out short category);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_getGroup")]
        public static extern int GetGroup(nint thread, GlossaryHandle cfi, out short group);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_isEquity")]
        public static extern int IsEquity(nint thread, GlossaryHandle cfi, out int flag);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_isDebtInstrument")]
        public static extern int IsDebtInstrument(nint thread, GlossaryHandle cfi, out int flag);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_isEntitlement")]
        public static extern int IsEntitlement(nint thread, GlossaryHandle cfi, out int flag);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_isOption")]
        public static extern int IsOption(nint thread, GlossaryHandle cfi, out int flag);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_isFuture")]
        public static extern int IsFuture(nint thread, GlossaryHandle cfi, out int flag);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_isOther")]
        public static extern int IsOther(nint thread, GlossaryHandle cfi, out int flag);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_decipher")]
        public static extern int Decipher(nint thread, GlossaryHandle cfi, out ListNative<JavaObjectHandle>* values);

        [DllImport(ImportInfo.DllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true, EntryPoint = "dxfg_v4_CFI_describe")]
        public static extern int Describe(nint thread, GlossaryHandle cfi, out nint description);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Attribute_getName")]
        public static extern int AttributeGetName(nint thread, GlossaryHandle attribute, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Attribute_getDescription")]
        public static extern int AttributeGetDescription(nint thread, GlossaryHandle attribute, out nint description);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Attribute_getValues")]
        public static extern int AttributeGetValues(
            nint thread,
            GlossaryHandle attribute,
            out ListNative<JavaObjectHandle>* values);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Value_getAttribute")]
        public static extern int ValueGetAttribute(nint thread, GlossaryHandle value, out nint attribute);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Value_getCode")]
        public static extern int ValueGetCode(nint thread, GlossaryHandle value, out short code);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Value_getName")]
        public static extern int ValueGetName(nint thread, GlossaryHandle value, out nint name);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_CFI_Value_getDescription")]
        public static extern int ValueGetDescription(nint thread, GlossaryHandle value, out nint description);
    }
}
