// <copyright file="LoginNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net.Native.Auth;

/// <summary>
/// The function of a native login handler (<c>dxfg_v4_login_handler_func</c>): a server asks for a login.
/// It runs on the thread that reads the connection and owns the request handle.
/// </summary>
/// <param name="thread">The isolate thread of the connection.</param>
/// <param name="request">The handle of the new request (<c>dxfg_v4_login_request_t*</c>).</param>
/// <param name="reason">The text of the server, a NUL-terminated UTF-8 string valid during the call only.</param>
/// <param name="userData">The user data given to <see cref="ILoginNative.NewHandler"/>.</param>
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate void LoginHandlerFunc(nint thread, nint request, nint reason, GCHandle userData);

/// <summary>
/// The native operations of the login handlers and the login requests. The handle classes call them through this
/// interface, so the tests can count the calls that the data flow of a connection does not show.
/// </summary>
internal interface ILoginNative
{
    /// <summary>
    /// Creates a native login handler (<c>dxfg_v4_LoginHandler_new</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="name">The name of the handler, unique in the isolate (see <see cref="LoginNative.IsValidName"/>).
    /// </param>
    /// <param name="initialToken">The initial token or <c>null</c> for none; the library keeps its own reference.
    /// </param>
    /// <param name="function">The function to call on the login requests; it must stay alive until the release.</param>
    /// <param name="userData">The user data to pass to the function.</param>
    /// <returns>The handle of the handler; release it with <see cref="ReleaseHandler"/>.</returns>
    /// <exception cref="JavaException">If the native call failed, e.g. a handler with the name exists.</exception>
    /// <exception cref="NotSupportedException">If the library has no login handlers.</exception>
    nint NewHandler(
        nint thread,
        string name,
        AuthTokenHandle? initialToken,
        LoginHandlerFunc function,
        GCHandle userData);

    /// <summary>
    /// Replaces the current token of a handler (<c>dxfg_v4_LoginHandler_setToken</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="handler">The handle of the handler.</param>
    /// <param name="token">The new token or <c>null</c> to clear it.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    void SetToken(nint thread, nint handler, AuthTokenHandle? token);

    /// <summary>
    /// Answers a login request with a token (<c>dxfg_v4_LoginRequest_complete</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="request">The handle of the request.</param>
    /// <param name="token">The token.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    void Complete(nint thread, nint request, AuthTokenHandle token);

    /// <summary>
    /// Fails a login request (<c>dxfg_v4_LoginRequest_fail</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="request">The handle of the request.</param>
    /// <param name="message">The message for the log of the library, or <c>null</c>; it must not contain a secret.
    /// </param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    /// <exception cref="ArgumentException">If the message contains a NUL character.</exception>
    void Fail(nint thread, nint request, string? message);

    /// <summary>
    /// Releases the handle of a handler (<c>dxfg_v4_JavaObjectHandler_release</c>): the release of the last handle
    /// fails the pending requests, waits for the calls of the function in progress on other threads and frees the name.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="handler">The handle of the handler.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    void ReleaseHandler(nint thread, nint handler);

    /// <summary>
    /// Releases the handle of a request (<c>dxfg_v4_JavaObjectHandler_release</c>). It does not answer the request.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="request">The handle of the request.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    void ReleaseRequest(nint thread, nint request);
}

/// <summary>
/// The native login handler functions of <c>dxfg_v4_endpoint.h</c> (experimental in the Graal Native SDK 3.20.0, stable
/// since 3.21.0), and the gate that calls them only on a library they match.
/// </summary>
internal sealed class LoginNative : ILoginNative
{
    /// <summary>
    /// The first version of the Graal Native SDK whose login handlers this API calls: the older ones have another
    /// advanced revision (<see cref="FeatureNative.AdvancedRevision"/>).
    /// </summary>
    public const string SinceVersion = "4.0.0";

    private LoginNative()
    {
    }

    /// <summary>
    /// Gets the instance that calls the loaded native library.
    /// </summary>
    public static LoginNative Default { get; } = new();

    /// <summary>
    /// Throws when the advanced revision of the library is not the one of this API. The library defines no feature name
    /// for the login handlers, so the revision tells a library that is too old; <see cref="NewHandler"/> turns a
    /// missing function into the same exception.
    /// </summary>
    /// <param name="features">The feature check of the library.</param>
    /// <exception cref="NotSupportedException">If the advanced revision of the library is not the one of this API.
    /// </exception>
    /// <exception cref="JavaException">If the check failed in the library.</exception>
    public static void RequireSupported(FeatureNative features)
    {
        var revision = features.LibraryAdvancedRevision;
        if (revision != FeatureNative.AdvancedRevision)
        {
            throw NotSupported(
                $"the library has advanced revision {revision}, the API needs revision {FeatureNative.AdvancedRevision}");
        }
    }

    /// <summary>
    /// Returns whether a name follows the rules of the library: it is not empty and has no white space and none of the
    /// characters <c>[](),</c>, which end the value of an address property.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns><c>true</c> if the library accepts the name.</returns>
    public static bool IsValidName(string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        foreach (var c in name)
        {
            if (char.IsWhiteSpace(c) || c is '[' or ']' or '(' or ')' or ',')
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public nint NewHandler(
        nint thread,
        string name,
        AuthTokenHandle? initialToken,
        LoginHandlerFunc function,
        GCHandle userData)
    {
        var namePtr = GlossaryNative.ToUtf8(name, nameof(name));
        try
        {
            var status = Import.NewHandler(
                thread,
                namePtr,
                initialToken ?? new AuthTokenHandle(),
                function,
                userData,
                out var handler);
            Check(thread, status);
            return handler;
        }
        catch (EntryPointNotFoundException)
        {
            throw NotSupported("the library has no login handlers");
        }
        finally
        {
            GlossaryNative.FreeUtf8(namePtr);
        }
    }

    /// <inheritdoc/>
    public void SetToken(nint thread, nint handler, AuthTokenHandle? token) =>
        Check(thread, Import.SetToken(thread, handler, token ?? new AuthTokenHandle()));

    /// <inheritdoc/>
    public void Complete(nint thread, nint request, AuthTokenHandle token) =>
        Check(thread, Import.Complete(thread, request, token));

    /// <inheritdoc/>
    public void Fail(nint thread, nint request, string? message)
    {
        var messagePtr = GlossaryNative.ToUtf8(message, nameof(message));
        try
        {
            Check(thread, Import.Fail(thread, request, messagePtr));
        }
        finally
        {
            GlossaryNative.FreeUtf8(messagePtr);
        }
    }

    /// <inheritdoc/>
    public void ReleaseHandler(nint thread, nint handler) =>
        Check(thread, Import.Release(thread, handler));

    /// <inheritdoc/>
    public void ReleaseRequest(nint thread, nint request) =>
        Check(thread, Import.Release(thread, request));

    private static NotSupportedException NotSupported(string why) =>
        new($"The login handlers need the Graal Native SDK {SinceVersion} or a later version with the same " +
            $"experimental functions: {why}.");

    private static void Check(nint thread, int status)
    {
        if (status >= 0)
        {
            return;
        }

        ErrorCheck.SafeCallOnThread(thread, status);
        throw new JavaException($"The native call failed with status {status} and no exception", null, null);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_LoginHandler_new")]
        public static extern int NewHandler(
            nint thread,
            nint name,
            AuthTokenHandle initialToken,
            LoginHandlerFunc function,
            GCHandle userData,
            out nint handler);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_LoginHandler_setToken")]
        public static extern int SetToken(nint thread, nint handler, AuthTokenHandle token);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_LoginRequest_complete")]
        public static extern int Complete(nint thread, nint request, AuthTokenHandle token);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_LoginRequest_fail")]
        public static extern int Fail(nint thread, nint request, nint message);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }
}
