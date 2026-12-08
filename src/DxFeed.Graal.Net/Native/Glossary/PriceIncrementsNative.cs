// <copyright file="PriceIncrementsNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using static DxFeed.Graal.Net.Native.Glossary.GlossaryNative;

namespace DxFeed.Graal.Net.Native.Glossary;

/// <summary>
/// The <c>dxfg_v4_PriceIncrements_</c> functions.
/// </summary>
internal static class PriceIncrementsNative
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

    public static GlossaryHandle ValueOf(double increment)
    {
        var thread = CurrentThread;
        return TakeHandle(thread, Import.ValueOfIncrement(thread, increment, out var handle), handle);
    }

    public static unsafe GlossaryHandle ValueOf(IEnumerable<double>? increments)
    {
        if (increments == null)
        {
            return ValueOf((string?)null);
        }

        var array = increments.ToArray();
        var thread = CurrentThread;
        fixed (double* elements = array)
        {
            var list = new DoubleListNative { Size = array.Length, Elements = elements };
            return TakeHandle(thread, Import.ValueOfIncrements(thread, &list, out var handle), handle);
        }
    }

    public static string GetText(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.GetText(thread, handle, out var text), text);
    }

    public static unsafe double[] GetPriceIncrements(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetPriceIncrements(thread, handle, out var list));
        try
        {
            if (list == null)
            {
                return Array.Empty<double>();
            }

            var result = new double[list->Size];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = list->Elements[i];
            }

            return result;
        }
        finally
        {
            if (list != null)
            {
                Check(thread, Import.ReleaseDoubleList(thread, list));
            }
        }
    }

    public static double GetPriceIncrement(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetPriceIncrement(thread, handle, out var result));
        return result;
    }

    public static double GetPriceIncrement(GlossaryHandle handle, double price)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetPriceIncrementForPrice(thread, handle, price, out var result));
        return result;
    }

    public static double GetPriceIncrement(GlossaryHandle handle, double price, int direction)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetPriceIncrementForPriceAndDirection(thread, handle, price, direction, out var result));
        return result;
    }

    public static int GetPricePrecision(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetPricePrecision(thread, handle, out var result));
        return result;
    }

    public static int GetPricePrecision(GlossaryHandle handle, double price)
    {
        var thread = CurrentThread;
        Check(thread, Import.GetPricePrecisionForPrice(thread, handle, price, out var result));
        return result;
    }

    public static double RoundPrice(GlossaryHandle handle, double price)
    {
        var thread = CurrentThread;
        Check(thread, Import.RoundPrice(thread, handle, price, out var result));
        return result;
    }

    public static double RoundPrice(GlossaryHandle handle, double price, int direction)
    {
        var thread = CurrentThread;
        Check(thread, Import.RoundPriceWithDirection(thread, handle, price, direction, out var result));
        return result;
    }

    /// <summary>
    /// Rounds the price with a rounding mode; the mode must be a defined value 0..7 (v4 has no range check).
    /// </summary>
    /// <param name="handle">The price increments.</param>
    /// <param name="price">The price.</param>
    /// <param name="roundingMode">The ordinal of <c>java.math.RoundingMode</c>.</param>
    /// <returns>The rounded price.</returns>
    public static double RoundPriceWithRoundingMode(GlossaryHandle handle, double price, int roundingMode)
    {
        var thread = CurrentThread;
        Check(thread, Import.RoundPriceWithRoundingMode(thread, handle, price, roundingMode, out var result));
        return result;
    }

    public static double IncrementPrice(GlossaryHandle handle, double price, int direction)
    {
        var thread = CurrentThread;
        Check(thread, Import.IncrementPrice(thread, handle, price, direction, out var result));
        return result;
    }

    public static double IncrementPrice(GlossaryHandle handle, double price, int direction, double step)
    {
        var thread = CurrentThread;
        Check(thread, Import.IncrementPriceWithStep(thread, handle, price, direction, step, out var result));
        return result;
    }

    private static unsafe class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_EMPTY")]
        public static extern int Empty(nint thread, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_valueOf")]
        public static extern int ValueOf(nint thread, nint text, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_valueOfIncrement")]
        public static extern int ValueOfIncrement(nint thread, double increment, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_valueOfIncrements")]
        public static extern int ValueOfIncrements(nint thread, DoubleListNative* increments, out nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getText")]
        public static extern int GetText(nint thread, GlossaryHandle handle, out nint text);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getPriceIncrements")]
        public static extern int GetPriceIncrements(nint thread, GlossaryHandle handle, out DoubleListNative* list);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getPriceIncrement")]
        public static extern int GetPriceIncrement(nint thread, GlossaryHandle handle, out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getPriceIncrementForPrice")]
        public static extern int GetPriceIncrementForPrice(
            nint thread,
            GlossaryHandle handle,
            double price,
            out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getPriceIncrementForPriceAndDirection")]
        public static extern int GetPriceIncrementForPriceAndDirection(
            nint thread,
            GlossaryHandle handle,
            double price,
            int direction,
            out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getPricePrecision")]
        public static extern int GetPricePrecision(nint thread, GlossaryHandle handle, out int result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_getPricePrecisionForPrice")]
        public static extern int GetPricePrecisionForPrice(
            nint thread,
            GlossaryHandle handle,
            double price,
            out int result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_roundPrice")]
        public static extern int RoundPrice(nint thread, GlossaryHandle handle, double price, out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_roundPriceWithDirection")]
        public static extern int RoundPriceWithDirection(
            nint thread,
            GlossaryHandle handle,
            double price,
            int direction,
            out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_roundPriceWithRoundingMode")]
        public static extern int RoundPriceWithRoundingMode(
            nint thread,
            GlossaryHandle handle,
            double price,
            int roundingMode,
            out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_incrementPrice")]
        public static extern int IncrementPrice(
            nint thread,
            GlossaryHandle handle,
            double price,
            int direction,
            out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PriceIncrements_incrementPriceWithStep")]
        public static extern int IncrementPriceWithStep(
            nint thread,
            GlossaryHandle handle,
            double price,
            int direction,
            double step,
            out double result);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_double_list_release")]
        public static extern int ReleaseDoubleList(nint thread, DoubleListNative* list);
    }
}
