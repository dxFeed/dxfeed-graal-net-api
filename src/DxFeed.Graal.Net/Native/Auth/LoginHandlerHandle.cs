// <copyright file="LoginHandlerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using System.Threading;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Auth;

/// <summary>
/// The handle of a native login handler (<c>dxfg_v4_login_handler_t</c>).
/// <br/>
/// The user data of the native handler is a <see cref="GCHandle"/> to a state object that must not refer to this
/// handle, so the handle can be finalized when its owner drops it. The release deactivates the state, releases the
/// native handler, which fails the pending requests, waits for the calls in progress on other threads and starts no
/// call after it, and only then frees the user data; if the native release fails, the user data is kept (leaked) so
/// that a late call cannot see a freed handle. The release may run on a call of the function: the library does not
/// wait for the call on the releasing thread.
/// <br/>
/// Do not put instances in hashed collections or compare them: <see cref="JavaHandle"/> implements
/// <see cref="object.GetHashCode"/> and <see cref="object.Equals(object)"/> with native calls.
/// </summary>
internal sealed class LoginHandlerHandle : JavaHandle
{
    private readonly ILoginNative _native;
    private readonly Action _deactivate;
    private readonly object _releaseLock = new();
    private GCHandle _userData;
    private bool _releaseEnded;

    private LoginHandlerHandle(ILoginNative native, Action deactivate)
    {
        _native = native;
        _deactivate = deactivate;
    }

    /// <summary>
    /// Creates a native login handler.
    /// </summary>
    /// <param name="native">The native operations.</param>
    /// <param name="name">The unique name of the handler.</param>
    /// <param name="initialToken">The initial token or <c>null</c> for none.</param>
    /// <param name="function">The function to call on the login requests; a static delegate that stays alive.</param>
    /// <param name="userData">The object the function receives as its user data; it must not refer to the handle.
    /// </param>
    /// <param name="deactivate">The action that stops the calls of the user code; the release runs it first.</param>
    /// <returns>The handle.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    /// <exception cref="NotSupportedException">If the library has no login handlers.</exception>
    public static LoginHandlerHandle Create(
        ILoginNative native,
        string name,
        AuthTokenHandle? initialToken,
        LoginHandlerFunc function,
        object userData,
        Action deactivate)
    {
        var handler = new LoginHandlerHandle(native, deactivate);
        handler._userData = GCHandle.Alloc(userData, GCHandleType.Normal);
        try
        {
            handler.SetHandle(native.NewHandler(CurrentThread, name, initialToken, function, handler._userData));
            return handler;
        }
        catch (Exception)
        {
            handler._userData.Free();
            handler.SetHandleAsInvalid();
            throw;
        }
    }

    /// <summary>
    /// Replaces the current token of the handler.
    /// </summary>
    /// <param name="token">The new token or <c>null</c> to clear it.</param>
    /// <exception cref="ObjectDisposedException">If the handle is released.</exception>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void SetToken(AuthTokenHandle? token)
    {
        var added = false;
        try
        {
            DangerousAddRef(ref added);
            _native.SetToken(CurrentThread, handle, token);
        }
        finally
        {
            if (added)
            {
                DangerousRelease();
            }
        }
    }

    /// <summary>
    /// Waits until the release of the native handler has ended, on this thread or another one.
    /// Call it only after <see cref="SafeHandle.Dispose()"/>.
    /// </summary>
    public void WaitReleased()
    {
        lock (_releaseLock)
        {
            while (!_releaseEnded)
            {
                Monitor.Wait(_releaseLock);
            }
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
            LoginErrors.Write("Failed to release a login handler", e);
            return false;
        }
        finally
        {
            lock (_releaseLock)
            {
                _releaseEnded = true;
                Monitor.PulseAll(_releaseLock);
            }
        }
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        _deactivate();
        _native.ReleaseHandler(CurrentThread, handle);
        if (_userData.IsAllocated)
        {
            _userData.Free();
        }
    }
}
