// <copyright file="ListenerRegistry.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Ipf;

/// <summary>
/// The registrations of the .NET listeners of one native object (an instrument profile collector or connection) and
/// their native listener handles. As in Java, every addition is one more registration: a listener added twice is
/// notified twice until it is removed twice; a removal takes the earliest registration.
/// <para>
/// The native addition and removal run under the lock of the registry, so the registry always matches the native
/// listeners; they must not wait for a notification of a listener. A handle is released outside the lock: the release
/// deactivates the native listener and waits for its notifications in progress on other threads, and such a
/// notification may wait for the lock (a listener that adds or removes a listener of the same object).
/// </para>
/// <para>
/// Unlike <see cref="HandleMap{TListener,THandle}"/>, which keeps the native calls out of its lock, this registry
/// owns the native calls and can be closed.
/// </para>
/// </summary>
/// <typeparam name="TListener">The type of the .NET listener.</typeparam>
/// <typeparam name="THandle">The type of the native listener handle.</typeparam>
internal sealed class ListenerRegistry<TListener, THandle>
    where TListener : class
    where THandle : JavaHandle
{
    private readonly object syncRoot = new();
    private readonly Dictionary<TListener, List<THandle>> registrations = new();
    private readonly Func<TListener, THandle> createHandle;
    private readonly Action<THandle> addNative;
    private readonly Action<THandle> removeNative;
    private bool closed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ListenerRegistry{TListener,THandle}"/> class.
    /// </summary>
    /// <param name="createHandle">Creates the native handle of a listener.</param>
    /// <param name="addNative">Adds a handle to the native object.</param>
    /// <param name="removeNative">Removes a handle from the native object.</param>
    public ListenerRegistry(
        Func<TListener, THandle> createHandle,
        Action<THandle> addNative,
        Action<THandle> removeNative)
    {
        this.createHandle = createHandle;
        this.addNative = addNative;
        this.removeNative = removeNative;
    }

    /// <summary>
    /// Adds a registration of the listener. After <see cref="Close"/> the listener is ignored.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ArgumentNullException">The listener is <c>null</c>.</exception>
    public void Add(TListener listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        lock (syncRoot)
        {
            if (closed)
            {
                return;
            }

            var handle = createHandle(listener);
            try
            {
                addNative(handle);
            }
            catch (Exception)
            {
                handle.Dispose();
                throw;
            }

            if (!registrations.TryGetValue(listener, out var handles))
            {
                handles = new List<THandle>();
                registrations.Add(listener, handles);
            }

            handles.Add(handle);
        }
    }

    /// <summary>
    /// Removes the earliest registration of the listener, if there is one, and releases its handle.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ArgumentNullException">The listener is <c>null</c>.</exception>
    public void Remove(TListener listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        THandle handle;
        lock (syncRoot)
        {
            if (!registrations.TryGetValue(listener, out var handles))
            {
                return;
            }

            handle = handles[0];
            removeNative(handle);
            handles.RemoveAt(0);
            if (handles.Count == 0)
            {
                registrations.Remove(listener);
            }
        }

        handle.Dispose();
    }

    /// <summary>
    /// Releases the handles of all registrations without the native removal and ignores later additions. The native
    /// object keeps its listeners, but the released ones are not called anymore.
    /// </summary>
    public void Close()
    {
        var released = new List<THandle>();
        lock (syncRoot)
        {
            closed = true;
            foreach (var handles in registrations.Values)
            {
                released.AddRange(handles);
            }

            registrations.Clear();
        }

        foreach (var handle in released)
        {
            handle.Dispose();
        }
    }
}
