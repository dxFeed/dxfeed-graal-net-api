// <copyright file="InstrumentProfileWriterNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;
using static DxFeed.Graal.Net.Native.Graal.Isolate;

namespace DxFeed.Graal.Net.Native.Ipf;

/// <summary>
/// Writes instrument profiles with the Java writer of the Graal Native SDK
/// (<c>dxfg_v4_InstrumentProfileWriter_*</c>), so the output is the one of Java.
/// </summary>
internal static unsafe class InstrumentProfileWriterNative
{
    public static void WriteToFile(string file, IReadOnlyList<InstrumentProfile> profiles)
    {
        using var list = new NativeProfileList(profiles);
        SafeCall(Import.WriteToFile(CurrentThread, file, list.Pointer));
    }

    public static void Write(Stream stream, string name, IReadOnlyList<InstrumentProfile> profiles)
    {
        ByteListNative* bytes;
        using (var list = new NativeProfileList(profiles))
        {
            SafeCall(Import.WriteToBytes(CurrentThread, name, list.Pointer, out bytes));
        }

        try
        {
            if (bytes->Size > 0)
            {
                using var data = new UnmanagedMemoryStream(bytes->Elements, bytes->Size);
                data.CopyTo(stream);
            }
        }
        finally
        {
            SafeCall(Import.ReleaseBytes(CurrentThread, bytes));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByteListNative
    {
        public int Size;
        public byte* Elements;
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileWriter_writeToFile")]
        public static extern int WriteToFile(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string file,
            ListNative<InstrumentProfileNative>* profiles);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileWriter_writeToBytes")]
        public static extern int WriteToBytes(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string name,
            ListNative<InstrumentProfileNative>* profiles,
            out ByteListNative* bytes);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_byte_list_release")]
        public static extern int ReleaseBytes(nint thread, ByteListNative* bytes);
    }
}
