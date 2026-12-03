// <copyright file="LoginRequestHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Threading;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Auth;

/// <summary>
/// The handle of a native login request (<c>dxfg_v4_login_request_t</c>), which the function of a login handler owns.
/// <br/>
/// The answer state goes pending, answering, answered: an answer takes the request from pending to answering with a
/// compare-exchange, so only the first answer reaches the library; a successful native call makes it answered, a failed
/// one returns it to pending. Releasing the native handle does not answer the request, so the release first fails a
/// request that is still pending: a request that nobody answered is failed when the GC finalizes its handle.
/// <br/>
/// Do not put instances in hashed collections or compare them: <see cref="JavaHandle"/> implements
/// <see cref="object.GetHashCode"/> and <see cref="object.Equals(object)"/> with native calls.
/// </summary>
internal sealed class LoginRequestHandle : JavaHandle
{
    /// <summary>
    /// The message of the fail of a request that is released without an answer.
    /// </summary>
    internal const string NotAnsweredMessage = "The login request was not answered.";

    private const int Pending = 0;
    private const int Answering = 1;
    private const int Answered = 2;

    private readonly ILoginNative _native;
    private int _state = Pending;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginRequestHandle"/> class that owns the native request.
    /// </summary>
    /// <param name="native">The native operations.</param>
    /// <param name="request">The handle of the request that the function of the handler received.</param>
    public LoginRequestHandle(ILoginNative native, nint request)
        : base(request) =>
        _native = native;

    /// <summary>
    /// Gets a value indicating whether the request is answered: a native answer succeeded.
    /// </summary>
    public bool IsAnswered =>
        Volatile.Read(ref _state) == Answered;

    /// <summary>
    /// Answers the request with a token, unless it is answered or being answered.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="token">The token.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed; the request stays pending.</exception>
    public void Complete(nint thread, AuthTokenHandle token) =>
        Answer(thread, token, null, true);

    /// <summary>
    /// Fails the request, unless it is answered or being answered.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="message">The message for the log of the library, or <c>null</c>; it must not contain a secret.
    /// </param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed; the request stays pending.</exception>
    /// <exception cref="ArgumentException">If the message contains a NUL character; the request stays pending.
    /// </exception>
    public void Fail(nint thread, string? message) =>
        Answer(thread, null, message, false);

    /// <summary>
    /// Fails the request like <see cref="Fail"/>, but never throws: an error is written to <see cref="Console.Error"/>
    /// with its type name only. For the code that must not throw into the library.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="message">The message for the log of the library; it must not contain a secret.</param>
    public void FailQuietly(nint thread, string message)
    {
        try
        {
            Fail(thread, message);
        }
        catch (Exception e)
        {
            LoginErrors.Write("Failed to fail a login request", e);
        }
    }

    /// <inheritdoc/>
    protected override bool ReleaseHandle()
    {
        try
        {
            Release();
            SetHandle(IntPtr.Zero);
            return true;
        }
        catch (Exception e)
        {
            LoginErrors.Write("Failed to release a login request", e);
            return false;
        }
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        // The release runs when no answer is in progress: an answer holds a reference to this handle.
        var thread = CurrentThread;
        if (Interlocked.CompareExchange(ref _state, Answered, Pending) == Pending)
        {
            try
            {
                _native.Fail(thread, handle, NotAnsweredMessage);
            }
            catch (Exception e)
            {
                LoginErrors.Write("Failed to fail a login request that was not answered", e);
            }
        }

        _native.ReleaseRequest(thread, handle);
    }

    private void Answer(nint thread, AuthTokenHandle? token, string? message, bool complete)
    {
        if (Interlocked.CompareExchange(ref _state, Answering, Pending) != Pending)
        {
            return;
        }

        var added = false;
        try
        {
            DangerousAddRef(ref added);
            if (complete)
            {
                _native.Complete(thread, handle, token!);
            }
            else
            {
                _native.Fail(thread, handle, message);
            }

            Volatile.Write(ref _state, Answered);
        }
        catch (Exception)
        {
            Volatile.Write(ref _state, Pending);
            throw;
        }
        finally
        {
            if (added)
            {
                DangerousRelease();
            }
        }
    }
}
