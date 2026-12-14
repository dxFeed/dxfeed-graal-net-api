// <copyright file="InstrumentProfileReaderHandle.cs" company="Devexperts LLC">
// Copyright © 2025 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Ipf;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class InstrumentProfileReaderHandle : JavaHandle
{
    private static readonly InstrumentProfileMarshaler _marshaler = new();

    public static string? ResolveSourceUrl(string address) =>
        SafeCall(Import.ResolveSourceUrl(CurrentThread, address, out var url), url);

    public static InstrumentProfileReaderHandle Create() =>
        SafeCall(Import.NativeCreate(CurrentThread, out var reader), reader);

    public long GetLastModified() =>
        SafeCall(Import.GetLastModified(CurrentThread, this, out var lastModified), lastModified);

    public bool WasComplete() =>
        SafeCall(Import.WasComplete(CurrentThread, this, out var complete), complete) != 0;

    public unsafe List<InstrumentProfile> ReadFromFile(string address, string? user, string? password)
    {
        SafeCall(Import.ReadFromFile(CurrentThread, this, address, user, password, out var ptr));
        return ConvertToProfiles(ptr);
    }

    public unsafe List<InstrumentProfile> ReadFromFile(string address, AuthToken? authToken)
    {
        var tokenHandle = authToken == null ? new AuthTokenHandle() : authToken.Handle;
        SafeCall(Import.ReadFromFile(CurrentThread, this, address, tokenHandle, out var ptr));
        return ConvertToProfiles(ptr);
    }

    /// <summary>
    /// Reads the profiles from the data of a stream: the SDK reads a Java input stream over a copy of the data.
    /// </summary>
    /// <param name="data">The buffer with the data.</param>
    /// <param name="length">The length of the data in the buffer.</param>
    /// <param name="address">The origin of the stream for the messages of the SDK, or <c>null</c> for the default.</param>
    /// <returns>The profiles.</returns>
    public unsafe List<InstrumentProfile> Read(byte[] data, int length, string? address)
    {
        InputStreamHandle inputStream;
        fixed (byte* bytes = data)
        {
            // The SDK copies the bytes, so the buffer stays pinned only during the call.
            inputStream = SafeCall(Import.NewInputStream(CurrentThread, bytes, length, out var result), result);
        }

        using (inputStream)
        {
            ListNative<IntPtr>* ptr;
            if (address == null)
            {
                SafeCall(Import.ReadCompressed(CurrentThread, this, inputStream, out ptr));
            }
            else
            {
                SafeCall(Import.ReadWithAddress(CurrentThread, this, inputStream, address, out ptr));
            }

            return ConvertToProfiles(ptr);
        }
    }

    private unsafe List<InstrumentProfile> ConvertToProfiles(ListNative<IntPtr>* handles)
    {
        try
        {
            var profiles = new List<InstrumentProfile>(handles->Size);
            for (var i = 0; i < handles->Size; i++)
            {
                var profile = (InstrumentProfile)_marshaler.ConvertNativeToManaged((IntPtr)handles->Elements[i])!;
                profiles.Add(profile);
            }

            return profiles;
        }
        finally
        {
            SafeCall(Import.ReleaseListWrapper(CurrentThread, handles));
        }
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
            EntryPoint = "dxfg_v4_InstrumentProfileReader_resolveSourceURL")]
        public static extern int ResolveSourceUrl(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string address,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string? url);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_new")]
        public static extern int NativeCreate(nint thread, out InstrumentProfileReaderHandle reader);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_getLastModified")]
        public static extern int GetLastModified(
            nint thread,
            InstrumentProfileReaderHandle reader,
            out long lastModified);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_wasComplete")]
        public static extern int WasComplete(
            nint thread,
            InstrumentProfileReaderHandle reader,
            out int complete);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_readFromFileWithUserAndPassword")]
        public static extern unsafe int ReadFromFile(
            nint thread,
            InstrumentProfileReaderHandle reader,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string address,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? user,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? password,
            out ListNative<IntPtr>* profiles);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_readFromFileWithToken")]
        public static extern unsafe int ReadFromFile(
            nint thread,
            InstrumentProfileReaderHandle reader,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string address,
            AuthTokenHandle authToken,
            out ListNative<IntPtr>* profiles);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_instrument_profile_data_list_release")]
        public static extern unsafe int ReleaseListWrapper(
            nint thread,
            ListNative<IntPtr>* list);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ByteArrayInputStream_new")]
        public static extern unsafe int NewInputStream(
            nint thread,
            byte* bytes,
            int size,
            out InputStreamHandle inputStream);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_readCompressed")]
        public static extern unsafe int ReadCompressed(
            nint thread,
            InstrumentProfileReaderHandle reader,
            InputStreamHandle inputStream,
            out ListNative<IntPtr>* profiles);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_InstrumentProfileReader_readWithAddress")]
        public static extern unsafe int ReadWithAddress(
            nint thread,
            InstrumentProfileReaderHandle reader,
            InputStreamHandle inputStream,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string address,
            out ListNative<IntPtr>* profiles);
    }
}
