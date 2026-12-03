// <copyright file="MessageConnectorListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Api.DXEndpoint;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Endpoint;

/// <summary>
/// The native listener of the message connectors of one endpoint
/// (<c>dxfg_v4_message_connector_listener_t</c>), which calls the managed listeners added to the endpoint.
/// <br/>
/// The listeners are kept in an array that is replaced, never changed, so a call reads it without a lock.
/// A call reads one snapshot of the changed connector and passes it to each listener while the handle is active.
/// <br/>
/// The user data of the native listener is a <see cref="GCHandle"/> to this object. It is freed by
/// <see cref="ReleaseAndFree"/> only after the native listener is released, because the release waits for the call in
/// progress and no call starts after it, so a callback never sees a freed handle.
/// <br/>
/// Do not put instances in hashed collections or compare them: <see cref="JavaHandle"/> implements
/// <see cref="object.GetHashCode"/> and <see cref="object.Equals(object)"/> with native calls.
/// </summary>
internal sealed class MessageConnectorListenerHandle : JavaHandle
{
    private static readonly ListenerFunc OnStateChangedDelegate = OnStateChanged;

    private readonly object _listenersLock = new();
    private readonly Func<nint, nint, MessageConnectorInfo> _read;
    private volatile MessageConnectorListener[] _listeners = Array.Empty<MessageConnectorListener>();
    private GCHandle _userData;
    private volatile bool _active = true;
    private bool _released;

    private MessageConnectorListenerHandle(Func<nint, nint, MessageConnectorInfo> read) =>
        _read = read;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ListenerFunc(nint thread, nint connector, GCHandle userData);

    /// <summary>
    /// Creates an active native listener with no managed listeners.
    /// </summary>
    /// <param name="read">
    /// The function that reads the snapshot of the changed connector from the isolate thread and the connector handle
    /// of a call. It runs on the thread of the native library that calls the listeners.
    /// </param>
    /// <returns>The created listener.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static MessageConnectorListenerHandle Create(Func<nint, nint, MessageConnectorInfo> read)
    {
        var listener = new MessageConnectorListenerHandle(read);
        listener._userData = GCHandle.Alloc(listener, GCHandleType.Normal);
        try
        {
            var handle = SafeCall(
                Import.New(CurrentThread, OnStateChangedDelegate, listener._userData, out var nativeHandle),
                nativeHandle);
            listener.SetHandle(handle);
            return listener;
        }
        catch (Exception)
        {
            listener._userData.Free();
            throw;
        }
    }

    /// <summary>
    /// Adds a managed listener. A listener added twice is called twice.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void Add(MessageConnectorListener listener)
    {
        lock (_listenersLock)
        {
            var listeners = new MessageConnectorListener[_listeners.Length + 1];
            Array.Copy(_listeners, listeners, _listeners.Length);
            listeners[listeners.Length - 1] = listener;
            _listeners = listeners;
        }
    }

    /// <summary>
    /// Removes the last addition of a managed listener; does nothing if it is not added.
    /// It does not wait for a call in progress.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void Remove(MessageConnectorListener listener)
    {
        lock (_listenersLock)
        {
            var index = Array.LastIndexOf(_listeners, listener);
            if (index < 0)
            {
                return;
            }

            var listeners = new MessageConnectorListener[_listeners.Length - 1];
            Array.Copy(_listeners, listeners, index);
            Array.Copy(_listeners, index + 1, listeners, index, listeners.Length - index);
            _listeners = listeners;
        }
    }

    /// <summary>
    /// Adds the native listener to an endpoint.
    /// </summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void AddTo(DXEndpointHandle endpoint) =>
        SafeCall(Import.Add(CurrentThread, endpoint, this));

    /// <summary>
    /// Removes the native listener from an endpoint. It does not wait for a call in progress.
    /// </summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void RemoveFrom(DXEndpointHandle endpoint) =>
        SafeCall(Import.Remove(CurrentThread, endpoint, this));

    /// <summary>
    /// Stops the notifications: a call that starts after this one returns at once,
    /// and a call in progress calls no further listener.
    /// </summary>
    public void Deactivate() =>
        _active = false;

    /// <summary>
    /// Deactivates the listener, releases the native listener and then frees the user data.
    /// Call it once, after the listener is removed from the endpoint.
    /// It may be called from a call of this listener: the native library does not wait for the call on the releasing
    /// thread. If the native release fails, the user data is kept (leaked) so that a late call cannot see a freed handle.
    /// </summary>
    public void ReleaseAndFree()
    {
        Deactivate();
        Dispose();
        if (_released && _userData.IsAllocated)
        {
            _userData.Free();
        }
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        SafeCall(Import.Release(CurrentThread, handle));
        _released = true;
    }

    private static void OnStateChanged(nint thread, nint connector, GCHandle userData)
    {
        try
        {
            if (!userData.IsAllocated || userData.Target is not MessageConnectorListenerHandle { _active: true } self)
            {
                return;
            }

            var listeners = self._listeners;
            if (listeners.Length == 0)
            {
                return;
            }

            var info = self._read(thread, connector);
            foreach (var listener in listeners)
            {
                // A listener may close the endpoint, which deactivates this handle.
                if (!self._active)
                {
                    return;
                }

                try
                {
                    listener(info);
                }
                catch (Exception e)
                {
                    // ToDo Add log entry.
                    Console.Error.WriteLine($"Exception in a message connector listener: {e}");
                }
            }
        }
        catch (Exception e)
        {
            // ToDo Add log entry.
            Console.Error.WriteLine($"Exception in a message connector listener: {e}");
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_MessageConnectorListener_new")]
        public static extern int New(
            nint thread,
            ListenerFunc listenerFunc,
            GCHandle userData,
            out nint listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_addMessageConnectorListener")]
        public static extern int Add(nint thread, DXEndpointHandle endpoint, MessageConnectorListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_DXEndpoint_removeMessageConnectorListener")]
        public static extern int Remove(nint thread, DXEndpointHandle endpoint, MessageConnectorListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }
}
