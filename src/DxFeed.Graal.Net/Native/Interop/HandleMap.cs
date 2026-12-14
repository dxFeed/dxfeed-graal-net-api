// <copyright file="HandleMap.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;

namespace DxFeed.Graal.Net.Native.Interop;

/// <summary>
/// The native handles of the listeners added to a native object: a listener added several times has a handle for each
/// addition. All the members are thread-safe.
/// </summary>
/// <typeparam name="TListener">The type of the listener.</typeparam>
/// <typeparam name="THandle">The type of the native handle of a listener.</typeparam>
internal sealed class HandleMap<TListener, THandle>
    where TListener : notnull
    where THandle : JavaHandle
{
    private readonly Dictionary<TListener, List<THandle>> listeners = new();
    private readonly Func<TListener, THandle> createHandle;
    private readonly object syncRoot = new();

    public HandleMap(Func<TListener, THandle> createHandle) =>
        this.createHandle = createHandle;

    /// <summary>
    /// Creates a handle for the listener and adds it to the map.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <returns>The new handle.</returns>
    public THandle Add(TListener listener)
    {
        lock (syncRoot)
        {
            var handle = createHandle(listener);
            if (!listeners.TryGetValue(listener, out var handles))
            {
                handles = new List<THandle>();
                listeners.Add(listener, handles);
            }

            handles.Add(handle);
            return handle;
        }
    }

    /// <summary>
    /// Removes a handle of the listener from the map: the one added last.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <param name="handle">The removed handle, or <c>null</c> if the listener has no handle.</param>
    /// <returns><c>true</c> if a handle is removed.</returns>
    public bool TryRemove(TListener listener, out THandle handle)
    {
        handle = null!;
        lock (syncRoot)
        {
            if (!listeners.TryGetValue(listener, out var handles))
            {
                return false;
            }

            handle = handles[handles.Count - 1];
            RemoveAt(listener, handles, handles.Count - 1);
            return true;
        }
    }

    /// <summary>
    /// Removes the given handle of the listener from the map, for an addition that failed.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <param name="handle">The handle returned by <see cref="Add"/>.</param>
    /// <returns><c>true</c> if the handle is removed; <c>false</c> if it is not in the map.</returns>
    public bool Remove(TListener listener, THandle handle)
    {
        lock (syncRoot)
        {
            if (!listeners.TryGetValue(listener, out var handles))
            {
                return false;
            }

            // By reference: JavaHandle.Equals compares the Java objects with a native call.
            for (var i = 0; i < handles.Count; ++i)
            {
                if (ReferenceEquals(handles[i], handle))
                {
                    RemoveAt(listener, handles, i);
                    return true;
                }
            }

            return false;
        }
    }

    private void RemoveAt(TListener listener, List<THandle> handles, int index)
    {
        handles.RemoveAt(index);
        if (handles.Count == 0)
        {
            listeners.Remove(listener);
        }
    }
}
