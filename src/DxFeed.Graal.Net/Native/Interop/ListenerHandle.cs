// <copyright file="ListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Native.Interop;

/// <summary>
/// A handle of a native listener whose user data is a <see cref="GCHandle"/> to the managed listener.
/// <br/>
/// The release of the handle deactivates the native listener: it waits for the calls in progress on other threads,
/// and no call starts after it. So the user data is freed right after the release, and needs no callback of the
/// garbage collector of Java. If the native release fails, the user data is kept (leaked), so that a late call cannot
/// see a freed handle.
/// </summary>
internal abstract class ListenerHandle : JavaHandle
{
    private GCHandle _userData;

    /// <summary>
    /// Creates a native listener that calls a managed one.
    /// </summary>
    /// <param name="listener">The managed listener, the target of the user data.</param>
    /// <param name="create">Creates the native listener with the user data.</param>
    /// <typeparam name="T">The type of the handle.</typeparam>
    /// <returns>The handle, which owns the user data.</returns>
    protected static T Create<T>(object listener, Func<GCHandle, T> create)
        where T : ListenerHandle
    {
        var userData = GCHandle.Alloc(listener, GCHandleType.Normal);
        try
        {
            var handle = create(userData);
            handle._userData = userData;
            return handle;
        }
        catch (Exception)
        {
            userData.Free();
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        base.Release();
        if (_userData.IsAllocated)
        {
            _userData.Free();
        }
    }
}
