// <copyright file="OrderBookModelListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Models;

/// <summary>
/// A native listener of the changes of an order book model (<c>dxfg_v4_OrderBookModelListener_new</c>) that calls
/// an action. After the handle is released the SDK calls the function no more and none of its calls is in progress,
/// so the user data is freed then.
/// </summary>
internal sealed class OrderBookModelListenerHandle : JavaHandle
{
    private static readonly ModelChangedFunc OnModelChangedDelegate = OnModelChanged;

    private readonly Action _notify;
    private GCHandle _userData;

    private OrderBookModelListenerHandle(Action notify) =>
        _notify = notify;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ModelChangedFunc(nint thread, nint model, GCHandle userData);

    /// <summary>
    /// Creates a native listener.
    /// </summary>
    /// <param name="notify">
    /// The action called on each change of a model the listener is added to. It must not throw: an exception it
    /// throws is written to <see cref="Console.Error"/> by its type.
    /// </param>
    /// <returns>The created listener.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static OrderBookModelListenerHandle Create(Action notify)
    {
        var listener = new OrderBookModelListenerHandle(notify);
        listener._userData = GCHandle.Alloc(listener, GCHandleType.Normal);
        try
        {
            var handle = SafeCall(
                Import.New(CurrentThread, OnModelChangedDelegate, listener._userData, out var nativeHandle),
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

    /// <inheritdoc/>
    protected override void Release()
    {
        SafeCall(Import.Release(CurrentThread, handle));

        // The SDK no longer calls the function: the user data can be freed.
        if (_userData.IsAllocated)
        {
            _userData.Free();
        }
    }

    private static void OnModelChanged(nint thread, nint model, GCHandle userData)
    {
        try
        {
            if (userData.IsAllocated && userData.Target is OrderBookModelListenerHandle listener)
            {
                listener._notify();
            }
        }
        catch (Exception e)
        {
            // ToDo Add log entry.
            Console.Error.WriteLine($"Exception in a listener of an order book model: {e.GetType().FullName}");
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OrderBookModelListener_new")]
        public static extern int New(
            nint thread,
            ModelChangedFunc function,
            GCHandle userData,
            out nint listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }
}
