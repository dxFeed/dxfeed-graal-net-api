// <copyright file="AdditionalUnderlyingsNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.Glossary.GlossaryNative;

namespace DxFeed.Graal.Net.Native.Glossary;

/// <summary>
/// The <c>dxfg_v4_AdditionalUnderlyings_</c> functions.
/// </summary>
internal static class AdditionalUnderlyingsNative
{
    public static GlossaryHandle Empty()
    {
        var thread = CurrentThread;
        return TakeHandle(thread, Import.Empty(thread, out var handle), handle);
    }

    public static GlossaryHandle ValueOf(string? text)
    {
        var thread = CurrentThread;
        var textPtr = ToUtf8(text, nameof(text));
        try
        {
            return TakeHandle(thread, Import.ValueOf(thread, textPtr, out var handle), handle);
        }
        finally
        {
            FreeUtf8(textPtr);
        }
    }

    public static unsafe GlossaryHandle ValueOf(IEnumerable<KeyValuePair<string, double>>? map)
    {
        if (map == null)
        {
            return ValueOf((string?)null);
        }

        var entries = map.ToArray();
        foreach (var entry in entries)
        {
            if (entry.Key == null)
            {
                throw new ArgumentException("The map contains a null symbol.", nameof(map));
            }
        }

        var thread = CurrentThread;
        var list = new StringToDoubleMapEntryListNative
        {
            Size = entries.Length,
            Elements = (StringToDoubleMapEntryNative*)Marshal.AllocHGlobal(
                Math.Max(1, entries.Length) * sizeof(StringToDoubleMapEntryNative)),
        };
        var filled = 0;
        try
        {
            for (; filled < entries.Length; filled++)
            {
                list.Elements[filled] = new StringToDoubleMapEntryNative
                {
                    Key = ToUtf8(entries[filled].Key, nameof(map)),
                    Value = entries[filled].Value,
                };
            }

            return TakeHandle(thread, Import.ValueOfMap(thread, &list, out var handle), handle);
        }
        finally
        {
            for (var i = 0; i < filled; i++)
            {
                FreeUtf8(list.Elements[i].Key);
            }

            Marshal.FreeHGlobal((nint)list.Elements);
        }
    }

    public static double GetSpc(string? text, string? symbol)
    {
        var textPtr = ToUtf8(text, nameof(text));
        if (HasNul(symbol))
        {
            // A text without a NUL character has no symbol with one.
            FreeUtf8(textPtr);
            return 0;
        }

        var thread = CurrentThread;
        var symbolPtr = ToUtf8(symbol, nameof(symbol));
        try
        {
            Check(thread, Import.GetSpcFromText(thread, textPtr, symbolPtr, out var spc));
            return spc;
        }
        finally
        {
            FreeUtf8(textPtr);
            FreeUtf8(symbolPtr);
        }
    }

    public static string GetText(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.GetText(thread, handle, out var text), text);
    }

    public static unsafe Dictionary<string, double> GetMap(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetMap(thread, handle, out var list));
        if (list == null)
        {
            return new Dictionary<string, double>();
        }

        try
        {
            var map = new Dictionary<string, double>(list->Size);
            for (var i = 0; i < list->Size; i++)
            {
                var entry = list->Elements[i];
                var key = Utf8StringMarshaler.PtrToStringUTF8(entry.Key) ?? string.Empty;
                map[key] = entry.Value;
            }

            return map;
        }
        finally
        {
            Check(thread, Import.ReleaseMap(thread, list));
        }
    }

    public static double GetSpc(GlossaryHandle handle, string? symbol)
    {
        if (HasNul(symbol))
        {
            // No instance has a symbol with a NUL character: every way to create one rejects it.
            return 0;
        }

        var thread = CurrentThread;
        var symbolPtr = ToUtf8(symbol, nameof(symbol));
        try
        {
            Check(thread, Import.GetSpc(thread, handle, symbolPtr, out var spc));
            return spc;
        }
        finally
        {
            FreeUtf8(symbolPtr);
        }
    }

    private static unsafe class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_EMPTY")]
        public static extern int Empty(nint thread, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_valueOf")]
        public static extern int ValueOf(nint thread, nint text, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_valueOfMap")]
        public static extern int ValueOfMap(nint thread, StringToDoubleMapEntryListNative* map, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_getSPCFromText")]
        public static extern int GetSpcFromText(nint thread, nint text, nint symbol, out double spc);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_getText")]
        public static extern int GetText(nint thread, GlossaryHandle handle, out nint text);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_getMap")]
        public static extern int GetMap(
            nint thread,
            GlossaryHandle handle,
            out StringToDoubleMapEntryListNative* map);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_AdditionalUnderlyings_getSPC")]
        public static extern int GetSpc(nint thread, GlossaryHandle handle, nint symbol, out double spc);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_string_to_double_map_entry_list_release")]
        public static extern int ReleaseMap(nint thread, StringToDoubleMapEntryListNative* map);
    }
}
