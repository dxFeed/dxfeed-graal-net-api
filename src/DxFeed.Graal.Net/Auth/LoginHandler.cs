// <copyright file="LoginHandler.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Auth;

/// <summary>
/// This is an experimental API, it may change in future versions.
/// A named source of the auth tokens of the connections, which renews a token without a restart of the application.
/// <br/>
/// An endpoint address selects the handler by its <see cref="Name"/> with the <c>login</c> property:
/// <c>host:port[login=callback:&lt;name&gt;]</c>; <see cref="Address"/> builds it. It works for QTP addresses and for
/// <c>dxlink:</c> addresses. A connection keeps its handler until the endpoint connects to another address
/// (<see cref="Api.DXEndpoint.Reconnect"/> keeps it).
/// <br/>
/// The handler keeps a current token: the initial token, the last one given to <see cref="SetToken"/> or the token of
/// the last completed request. Every new connection and every login request of a server sends the current token
/// without calling the handler if that token was not sent before; the handler is called with a
/// <see cref="LoginRequest"/> when there is no current token or the server rejected that same token. The reason the
/// handler receives is the text of the server: <c>LOGIN Required</c> at the first login and <c>Access denied</c>
/// after a rejected token for a QTP server, <c>UNAUTHORIZED</c> for a dxLink server, which gives it both at the first
/// login and after a rejected token.
/// <br/>
/// A handler is created with one of two shapes:
/// <list type="bullet">
/// <item><description>
/// a callback, which receives the request and the reason and answers the request with
/// <see cref="LoginRequest.Complete"/> or <see cref="LoginRequest.Fail"/>, during the call or later from any thread.
/// It runs on the thread that reads the connection, which receives nothing until the callback returns, so the
/// callback must not block: a token that takes time (an HTTP request) is fetched on another thread, which then answers
/// the request. A handler shared by several connections is called concurrently, so the callback must be thread-safe;
/// </description></item>
/// <item><description>
/// a token provider, which receives the reason and a cancellation token and returns the token. It runs on the thread
/// pool, once per request; the handler completes the request with the token, or fails it when the task faults, is
/// cancelled or gives <c>null</c>. <see cref="Dispose"/> cancels the cancellation token.
/// </description></item>
/// </list>
/// An exception thrown by the callback or the provider fails the request. The failure message sent to the native
/// library and the entry written to the log (<see cref="Logging"/>) carry the type name of the exception, never its
/// message, which may hold a token.
/// <br/>
/// A failed request, or one that nobody answers, leaves its connection without data until the server closes it (an
/// unauthorized connection is closed after the authentication timeout of the server, 5 minutes by default) and the
/// connection reconnects. To try again sooner, set a token with <see cref="SetToken"/> (or clear it), then call
/// <see cref="Api.DXEndpoint.Reconnect"/>.
/// <br/>
/// On a <c>dxlink:</c> address the handler cannot tell whether the server rejected the token it has: each connector
/// sends each current token once without a call, and a later login request with the same token (a new connection or
/// a rejection) calls the handler. Answer such a request with a token only when it is known to be still valid,
/// otherwise fetch a new one or fail the request: never answer a dxLink rejection with the same token, which is
/// rejected again and asks again, until the handler answers otherwise.
/// <br/>
/// Dispose the handler when it is no longer needed. Before that, close the endpoints that use it, or connect them to an
/// address that does not select it: a released handler leaves their connections open, they still send its current
/// token when they connect again, and every later login request of a server fails. <see cref="Api.DXEndpoint.Reconnect"/>
/// is not enough, because it keeps the handler. When the application drops a handler without
/// <see cref="Dispose"/>, the GC may release it, but only if its callback or provider does not refer to the handler.
/// <br/>
/// The names of the handlers are global in the process. An address of the form <c>[login=callback:&lt;text&gt;]</c>
/// always selects a handler: it no longer means the basic login of a user named <c>callback</c>; use
/// <see cref="Api.DXEndpoint.User"/> and <see cref="Api.DXEndpoint.Password"/> for such a user.
/// <br/>
/// The login handlers need the Graal Native SDK 3.20.0 or later. This class is thread-safe.
/// </summary>
/// <example>
/// <code>
/// using var handler = new LoginHandler((reason, cancellation) => FetchTokenAsync(cancellation));
/// using var endpoint = DXEndpoint.Create().Connect(handler.Address("demo.dxfeed.com:7300"));
/// // Before the token expires: the next connection sends the new token.
/// handler.SetToken(await FetchTokenAsync(CancellationToken.None));
/// </code>
/// </example>
[Experimental(ExperimentalApi.DiagnosticId, UrlFormat = ExperimentalApi.UrlFormat)]
public sealed class LoginHandler : IDisposable
{
    /// <summary>
    /// The message of the fail of a request that arrives while the handler is disposed.
    /// </summary>
    internal const string DisposedMessage = "The login handler is disposed.";

    private const string NamePrefix = "dxfeed-net-login-";

    private static readonly LoginHandlerFunc OnLoginDelegate = OnLogin;

    private static readonly Regex LoginProperty = new(
        @"[\[,]\s*login\s*=",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // The handler whose callback runs on this thread, so that a Dispose from the callback does not wait for itself.
    [ThreadStatic]
    private static Core? _calling;

    private readonly Core _core;
    private readonly LoginHandlerHandle _handle;
    private volatile bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginHandler"/> class with a callback that answers the requests.
    /// </summary>
    /// <param name="callback">
    /// The callback that receives each request and the reason of the server, and answers the request during the call
    /// or later from any thread. It runs on the thread that reads the connection and must not block. An exception it
    /// throws fails the request.
    /// </param>
    /// <param name="initialToken">
    /// The initial current token, sent to every new connection without a call, or <c>null</c> for none: then the first
    /// login request calls the callback.
    /// </param>
    /// <exception cref="ArgumentNullException">If <paramref name="callback"/> is <c>null</c>.</exception>
    /// <exception cref="NotSupportedException">If the native library has no login handlers (Graal Native SDK
    /// 3.20.0 is needed).</exception>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public LoginHandler(Action<LoginRequest, string> callback, AuthToken? initialToken = null)
        : this(callback, initialToken, LoginNative.Default)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginHandler"/> class with a provider that returns the tokens.
    /// </summary>
    /// <param name="provider">
    /// The provider that receives the reason of the server and a cancellation token and returns the token. It runs on
    /// the thread pool, once per request; the request is failed when the task faults, is cancelled or gives
    /// <c>null</c>. The cancellation token is cancelled by <see cref="Dispose"/>, which does not wait for a provider
    /// that is still running.
    /// </param>
    /// <param name="initialToken">
    /// The initial current token, sent to every new connection without a call, or <c>null</c> for none: then the first
    /// login request calls the provider.
    /// </param>
    /// <exception cref="ArgumentNullException">If <paramref name="provider"/> is <c>null</c>.</exception>
    /// <exception cref="NotSupportedException">If the native library has no login handlers (Graal Native SDK
    /// 3.20.0 is needed).</exception>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public LoginHandler(Func<string, CancellationToken, Task<AuthToken>> provider, AuthToken? initialToken = null)
        : this(provider, initialToken, LoginNative.Default)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginHandler"/> class with a callback over the native operations.
    /// </summary>
    /// <param name="callback">The callback.</param>
    /// <param name="initialToken">The initial token or <c>null</c>.</param>
    /// <param name="native">The native operations.</param>
    internal LoginHandler(Action<LoginRequest, string> callback, AuthToken? initialToken, ILoginNative native)
        : this(new Core(callback ?? throw new ArgumentNullException(nameof(callback)), null, native), initialToken)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginHandler"/> class with a provider over the native operations.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <param name="initialToken">The initial token or <c>null</c>.</param>
    /// <param name="native">The native operations.</param>
    internal LoginHandler(
        Func<string, CancellationToken, Task<AuthToken>> provider,
        AuthToken? initialToken,
        ILoginNative native)
        : this(new Core(null, provider ?? throw new ArgumentNullException(nameof(provider)), native), initialToken)
    {
    }

    private LoginHandler(Core core, AuthToken? initialToken)
    {
        LoginNative.RequireSupported(FeatureNative.Default);
        Name = NamePrefix + Guid.NewGuid().ToString("N");
        if (!LoginNative.IsValidName(Name))
        {
            throw new InvalidOperationException("The generated name of the login handler is not valid.");
        }

        _core = core;
        _handle = LoginHandlerHandle.Create(
            core.Native,
            Name,
            initialToken?.Handle,
            OnLoginDelegate,
            core,
            core.Deactivate);
    }

    /// <summary>
    /// Gets the unique name of the handler, which an address selects with <c>login=callback:&lt;name&gt;</c>.
    /// Use it to build an address that <see cref="Address"/> does not cover, such as a list of addresses.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Replaces the current token, e.g. before the token expires.
    /// <br/>
    /// Every later connection and login request of a server on the connections of the handler sends the new token
    /// without calling the handler. A connection that is already logged in keeps working on its token and sends the
    /// new one when it connects again: call <see cref="Api.DXEndpoint.Reconnect"/> after this method to switch at once.
    /// A request made before this call does not bring back its own token when it is answered later.
    /// <br/>
    /// A <c>null</c> token clears the current token, so the next connection or login request calls the handler.
    /// Clear it before a reconnect, not on a live connection: when the server asks that connection for a login again,
    /// the native library can fail the login with an internal error before it calls the handler.
    /// </summary>
    /// <param name="token">The new current token or <c>null</c> to clear it.</param>
    /// <exception cref="ObjectDisposedException">If the handler is disposed.</exception>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public void SetToken(AuthToken? token)
    {
        ThrowIfDisposed();
        try
        {
            _handle.SetToken(token?.Handle);
        }
        catch (ObjectDisposedException)
        {
            // The handle was released after the check above.
            throw new ObjectDisposedException(GetType().FullName);
        }
    }

    /// <summary>
    /// Adds <c>login=callback:&lt;name&gt;</c> to an endpoint address, so the address selects this handler.
    /// If the address ends with an option block <c>[...]</c>, the property is added at the end of the block;
    /// otherwise a block with the property is appended:
    /// <c>host:7300</c> gives <c>host:7300[login=callback:&lt;name&gt;]</c> and <c>host:7300[reconnectDelay=100]</c>
    /// gives <c>host:7300[reconnectDelay=100,login=callback:&lt;name&gt;]</c>. A <c>dxlink:</c> address is handled the
    /// same way. Build a list of addresses or an address with parentheses from <see cref="Name"/>.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The address that selects this handler.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="address"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If the address is empty or already has a <c>login</c> property.</exception>
    /// <exception cref="ObjectDisposedException">If the handler is disposed.</exception>
    public string Address(string address)
    {
        ThrowIfDisposed();
        if (address == null)
        {
            throw new ArgumentNullException(nameof(address));
        }

        if (address.Trim().Length == 0)
        {
            throw new ArgumentException("The address is empty.", nameof(address));
        }

        if (LoginProperty.IsMatch(address))
        {
            throw new ArgumentException("The address already has a login property.", nameof(address));
        }

        var property = "login=callback:" + Name;
        var last = address.Length - 1;
        if (address[last] != ']' || address.IndexOf('[') < 0)
        {
            return address + "[" + property + "]";
        }

        var separator = address[last - 1] == '[' ? string.Empty : ",";
        return address.Substring(0, last) + separator + property + "]";
    }

    /// <summary>
    /// Releases the handler: fails its pending requests, cancels the cancellation token of the provider and frees the
    /// name.
    /// <br/>
    /// It returns only after the callbacks in progress on other threads have returned, and the handler is not called
    /// after it returns; the one exception is a callback that is inside <see cref="SetToken"/> at that moment, which
    /// may still run the rest of its code. It does not wait for a provider that is still running: the request of that
    /// provider is already failed, and its later answer does nothing. It may be called from the callback of the
    /// handler. Do not call it while holding a lock that the callback takes: it would wait for the callback forever.
    /// <br/>
    /// It does not clear the token. Before it, close the endpoints that use the handler, or connect them to an address
    /// that does not select it: their connections stay open, send the current token when they connect again, and every
    /// later login request of a server fails. <see cref="Api.DXEndpoint.Reconnect"/> is not enough.
    /// <br/>
    /// A second call does nothing. <see cref="SetToken"/> and <see cref="Address"/> throw after it.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        _handle.Dispose();
        if (!ReferenceEquals(_calling, _core))
        {
            // Another thread may be releasing the handler, or a call that holds the handle may release it when it ends.
            _handle.WaitReleased();
        }
    }

    private static void OnLogin(nint thread, nint request, nint reason, GCHandle userData)
    {
        // The request is owned first, so every exit below fails it (an unanswered request stalls its connection) and
        // its handle is released when the GC finalizes it.
        LoginRequest? loginRequest = null;
        try
        {
            var core = userData.IsAllocated ? userData.Target as Core : null;
            loginRequest = new LoginRequest(new LoginRequestHandle(core?.Native ?? LoginNative.Default, request));
            if (core is not { IsActive: true })
            {
                loginRequest.Handle.FailQuietly(thread, DisposedMessage);
                return;
            }

            var reasonText = Utf8StringMarshaler.PtrToStringUTF8(reason) ?? string.Empty;
            if (core.Callback != null)
            {
                Call(thread, core, core.Callback, loginRequest, reasonText);
            }
            else
            {
                Provide(core, core.Provider!, loginRequest, reasonText);
            }
        }
        catch (Exception e)
        {
            LoginErrors.Write("Exception in a login handler", e);
            loginRequest?.Handle.FailQuietly(thread, $"The login handler failed with {LoginErrors.TypeName(e)}.");
        }
    }

    private static void Call(
        nint thread,
        Core core,
        Action<LoginRequest, string> callback,
        LoginRequest request,
        string reason)
    {
        var previous = _calling;
        _calling = core;
        try
        {
            callback(request, reason);
        }
        catch (Exception e)
        {
            LoginErrors.Write("Exception in a login callback", e);
            request.Handle.FailQuietly(thread, $"The login callback threw {LoginErrors.TypeName(e)}.");
        }
        finally
        {
            _calling = previous;
        }
    }

    private static void Provide(
        Core core,
        Func<string, CancellationToken, Task<AuthToken>> provider,
        LoginRequest request,
        string reason)
    {
        var cancellation = core.Cancellation;
        Task.Run(() => provider(reason, cancellation), cancellation)
            .ContinueWith(
                task => Answer(request, task),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default);
    }

    private static void Answer(LoginRequest request, Task<AuthToken> task)
    {
        nint thread = 0;
        try
        {
            thread = IsolateThread.CurrentThread;
            switch (task.Status)
            {
                case TaskStatus.RanToCompletion when task.Result != null:
                    request.Handle.Complete(thread, task.Result.Handle);
                    break;
                case TaskStatus.RanToCompletion:
                    request.Handle.FailQuietly(thread, "The login token provider gave no token.");
                    break;
                case TaskStatus.Canceled:
                    request.Handle.FailQuietly(thread, "The login token provider was cancelled.");
                    break;
                default:
                    var e = Unwrap(task.Exception!);
                    LoginErrors.Write("Exception in a login token provider", e);
                    request.Handle.FailQuietly(
                        thread,
                        $"The login token provider failed with {LoginErrors.TypeName(e)}.");
                    break;
            }
        }
        catch (Exception e)
        {
            LoginErrors.Write("Failed to answer a login request", e);
            if (thread != 0)
            {
                request.Handle.FailQuietly(thread, $"The login token was not sent: {LoginErrors.TypeName(e)}.");
            }
        }
    }

    private static Exception Unwrap(AggregateException e) =>
        e.InnerExceptions.Count == 1 ? e.InnerExceptions[0] : e;

    private void ThrowIfDisposed()
    {
#if NET7_0_OR_GREATER
        ObjectDisposedException.ThrowIf(_disposed, this);
#else
        if (_disposed)
        {
            throw new ObjectDisposedException(GetType().FullName);
        }
#endif
    }

    /// <summary>
    /// The state that the native handler refers to through its user data: the user code, the cancellation of the
    /// providers and the active flag. It must not refer to the <see cref="LoginHandler"/> or its handle, so that the
    /// GC can finalize a handler that the application dropped.
    /// </summary>
    // The cancellation source is never disposed: it has no timer and no linked token, and a provider may read its
    // token at any time.
#pragma warning disable CA1001
    private sealed class Core
#pragma warning restore CA1001
    {
        private readonly CancellationTokenSource _cancellationSource = new();
        private volatile bool _active = true;

        public Core(
            Action<LoginRequest, string>? callback,
            Func<string, CancellationToken, Task<AuthToken>>? provider,
            ILoginNative native)
        {
            Callback = callback;
            Provider = provider;
            Native = native;
            Cancellation = _cancellationSource.Token;
        }

        public Action<LoginRequest, string>? Callback { get; }

        public Func<string, CancellationToken, Task<AuthToken>>? Provider { get; }

        public ILoginNative Native { get; }

        public CancellationToken Cancellation { get; }

        public bool IsActive =>
            _active;

        /// <summary>
        /// Cancels the providers and stops the calls of the user code: a call that starts later fails its request.
        /// It runs first in the release of the native handler.
        /// </summary>
        public void Deactivate()
        {
            try
            {
                _cancellationSource.Cancel();
            }
            catch (Exception e)
            {
                LoginErrors.Write("Exception in a cancellation callback of a login token provider", e);
            }

            _active = false;
        }
    }
}
