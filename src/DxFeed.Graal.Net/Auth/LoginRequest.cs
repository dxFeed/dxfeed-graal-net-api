// <copyright file="LoginRequest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics.CodeAnalysis;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Auth;

/// <summary>
/// This is an experimental API, it may change in future versions.
/// A request of a server for a login, which a <see cref="LoginHandler"/> receives when a connection has no token to
/// send or the server rejected the token that was sent.
/// <br/>
/// Answer every request once, with <see cref="Complete"/> or <see cref="Fail"/>, during the callback of the handler or
/// later from any thread. Only the first answer counts; a later answer does nothing. A connection waits without data
/// until its request is answered.
/// <br/>
/// A failed request, or a request that nobody answers, leaves its connection without data until the server closes it
/// (an unauthorized connection is closed after the authentication timeout of the server, 5 minutes by default) and the
/// connection reconnects. To try again sooner, set a token with <see cref="LoginHandler.SetToken"/>, then call
/// <see cref="Api.DXEndpoint.Reconnect"/> on the endpoint.
/// <br/>
/// A request is not disposable: when the GC finalizes a request that nobody answered, it fails the request.
/// Do not rely on it: the GC may run much later.
/// </summary>
[Experimental(ExperimentalApi.DiagnosticId, UrlFormat = ExperimentalApi.UrlFormat)]
public sealed class LoginRequest
{
    private readonly LoginRequestHandle _handle;

    internal LoginRequest(LoginRequestHandle handle) =>
        _handle = handle;

    internal LoginRequestHandle Handle =>
        _handle;

    /// <summary>
    /// Answers the request with a token: the connection sends it to the server.
    /// The token also becomes the current token of the handler, unless <see cref="LoginHandler.SetToken"/> or another
    /// request changed the current token after this request was made.
    /// <br/>
    /// Call it during the callback of the handler or later, from any thread. Only the first answer counts: an answer
    /// to a request that is already answered does nothing, and so does an answer after the connection closed or after
    /// the handler was disposed, except that it still sets the current token by the rule above.
    /// <br/>
    /// On a <c>dxlink:</c> address, answer with a token only when it is known to be still valid: a dxLink server gives
    /// the same reason (<c>UNAUTHORIZED</c>) at the first login and after a rejected token, and an answer with a
    /// rejected token is rejected again and asks again.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="token"/> is <c>null</c>.</exception>
    /// <exception cref="JavaException">If the native call failed; the request stays unanswered.</exception>
    public void Complete(AuthToken token)
    {
        if (token == null)
        {
            throw new ArgumentNullException(nameof(token));
        }

        _handle.Complete(IsolateThread.CurrentThread, token.Handle);
    }

    /// <summary>
    /// Fails the request, e.g. when no token can be obtained. The native library logs the failure with the message.
    /// <br/>
    /// The connection of a failed request stays without data until the server closes it (after the authentication
    /// timeout of the server, 5 minutes by default) and reconnects. To try again sooner, set a token with
    /// <see cref="LoginHandler.SetToken"/>, then call <see cref="Api.DXEndpoint.Reconnect"/> on the endpoint.
    /// <br/>
    /// Call it during the callback of the handler or later, from any thread. Only the first answer counts: a fail of a
    /// request that is already answered does nothing.
    /// </summary>
    /// <param name="message">
    /// The message for the log, or <c>null</c>. It must not contain a secret: no token, password or text of an
    /// exception that may hold one.
    /// </param>
    /// <exception cref="ArgumentException">If the message contains a NUL character; the request stays unanswered.
    /// </exception>
    /// <exception cref="JavaException">If the native call failed; the request stays unanswered.</exception>
    public void Fail(string? message) =>
        _handle.Fail(IsolateThread.CurrentThread, message);
}
