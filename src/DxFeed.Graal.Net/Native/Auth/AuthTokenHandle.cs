// <copyright file="AuthTokenHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Auth;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class AuthTokenHandle : JavaHandle
{
    public static AuthTokenHandle ValueOf(string str) =>
        ErrorCheck.SafeCall(Import.ValueOf(CurrentThread, str, out var authToken), authToken);

    public static AuthTokenHandle CreateBasicToken(string userPassword) =>
        ErrorCheck.SafeCall(Import.CreateBasicToken(CurrentThread, userPassword, out var authToken), authToken);

    public static AuthTokenHandle CreateBasicToken(string user, string password) =>
        ErrorCheck.SafeCall(Import.CreateBasicToken(CurrentThread, user, password, out var authToken), authToken);

    public static AuthTokenHandle? CreateBasicTokenOrNull(string? user, string? password)
    {
        var status = Import.CreateBasicTokenOrNull(CurrentThread, user, password, out var authToken);
        var handle = ErrorCheck.SafeCall(status, authToken);
        return handle.IsInvalid ? null : handle;
    }

    public static AuthTokenHandle CreateBearerToken(string token) =>
        ErrorCheck.SafeCall(Import.CreateBearerToken(CurrentThread, token, out var authToken), authToken);

    public static AuthTokenHandle? CreateBearerTokenOrNull(string? token)
    {
        var status = Import.CreateBearerTokenOrNull(CurrentThread, token, out var authToken);
        var handle = ErrorCheck.SafeCall(status, authToken);
        return handle.IsInvalid ? null : handle;
    }

    public static AuthTokenHandle CreateCustomToken(string scheme, string value) =>
        ErrorCheck.SafeCall(Import.CreateCustomToken(CurrentThread, scheme, value, out var authToken), authToken);

    public string GetHttpAuthorization() =>
        ErrorCheck.SafeCall(Import.GetHttpAuthorization(CurrentThread, this, out var value), value);

    public string? GetUser() =>
        ErrorCheck.SafeCall(Import.GetUser(CurrentThread, this, out var value), value);

    public string? GetPassword() =>
        ErrorCheck.SafeCall(Import.GetPassword(CurrentThread, this, out var value), value);

    public string GetScheme() =>
        ErrorCheck.SafeCall(Import.GetScheme(CurrentThread, this, out var value), value);

    public string GetValue() =>
        ErrorCheck.SafeCall(Import.GetValue(CurrentThread, this, out var value), value);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_valueOf")]
        public static extern int ValueOf(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string str,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_createBasicToken")]
        public static extern int CreateBasicToken(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string userPassword,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_createBasicTokenWithUserAndPassword")]
        public static extern int CreateBasicToken(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string user,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string password,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_createBasicTokenOrNull")]
        public static extern int CreateBasicTokenOrNull(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? user,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? password,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_createBearerToken")]
        public static extern int CreateBearerToken(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? token,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_createBearerTokenOrNull")]
        public static extern int CreateBearerTokenOrNull(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string? token,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_createCustomToken")]
        public static extern int CreateCustomToken(
            nint thread,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string scheme,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            string value,
            out AuthTokenHandle authToken);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_getHttpAuthorization")]
        public static extern int GetHttpAuthorization(
            nint thread,
            AuthTokenHandle authToken,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string httpAuthorization);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_getUser")]
        public static extern int GetUser(
            nint thread,
            AuthTokenHandle authToken,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string? user);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_getPassword")]
        public static extern int GetPassword(
            nint thread,
            AuthTokenHandle authToken,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string? password);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_getScheme")]
        public static extern int GetScheme(
            nint thread,
            AuthTokenHandle authToken,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string scheme);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_AuthToken_getValue")]
        public static extern int GetValue(
            nint thread,
            AuthTokenHandle authToken,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string value);
    }
}
