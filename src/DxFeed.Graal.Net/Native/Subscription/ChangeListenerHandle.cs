// <copyright file="ChangeListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.SymbolMappers;
using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Subscription;

/// <summary>
/// The kind of subscription change that a <see cref="ChangeListenerHandle"/> reports.
/// </summary>
internal enum ChangeListenerKind
{
    /// <summary>
    /// Symbols were added to the subscription.
    /// </summary>
    SymbolsAdded,

    /// <summary>
    /// Symbols were removed from the subscription.
    /// </summary>
    SymbolsRemoved,

    /// <summary>
    /// The subscription was closed.
    /// </summary>
    SubscriptionClosed,

    /// <summary>
    /// The configuration of the subscription changed.
    /// </summary>
    ConfigurationChanged,
}

/// <summary>
/// A native subscription change listener (<c>dxfg_v4_observable_subscription_change_listener_t</c>) bound to one
/// managed handler. The native listener has only the callback of its <see cref="ChangeListenerKind"/>.
/// <br/>
/// The user data of the native listener is a <see cref="GCHandle"/> to this object. It is freed by
/// <see cref="ReleaseAndFree"/> only after the native listener is released, because the release waits for the calls in
/// progress and no call starts after it, so a callback never sees a freed handle.
/// <br/>
/// Do not put instances in hashed collections or compare them: <see cref="JavaHandle"/> implements
/// <see cref="object.GetHashCode"/> and <see cref="object.Equals(object)"/> with native calls.
/// </summary>
internal sealed class ChangeListenerHandle : JavaHandle
{
    private static readonly SymbolsChangedFunc OnSymbolsChangedDelegate = OnSymbolsChanged;
    private static readonly NotificationFunc OnNotificationDelegate = OnNotification;

    private readonly Action<ISet<object>?> _notify;
    private GCHandle _userData;
    private volatile bool _active = true;
    private bool _released;

    private ChangeListenerHandle(ChangeListenerKind kind, Delegate handler, Action<ISet<object>?> notify)
    {
        Kind = kind;
        Handler = handler;
        _notify = notify;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SymbolsChangedFunc(nint thread, nint symbols, GCHandle userData);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void NotificationFunc(nint thread, GCHandle userData);

    /// <summary>
    /// Gets the kind of change this listener reports.
    /// </summary>
    public ChangeListenerKind Kind { get; }

    /// <summary>
    /// Gets the user handler this listener was created for; it identifies the listener on removal.
    /// </summary>
    public Delegate Handler { get; }

    /// <summary>
    /// Creates an active native change listener.
    /// </summary>
    /// <param name="kind">The kind of change to report.</param>
    /// <param name="handler">The user handler that identifies the listener.</param>
    /// <param name="notify">
    /// The function called on a change while the listener is active: with a copy of the added or removed symbols
    /// for <see cref="ChangeListenerKind.SymbolsAdded"/> and <see cref="ChangeListenerKind.SymbolsRemoved"/>,
    /// with <c>null</c> otherwise. An exception it throws is written to the log
    /// (<see cref="DxFeed.Graal.Net.Logging"/>).
    /// </param>
    /// <returns>The created listener.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static ChangeListenerHandle Create(
        ChangeListenerKind kind,
        Delegate handler,
        Action<ISet<object>?> notify)
    {
        var listener = new ChangeListenerHandle(kind, handler, notify);
        listener._userData = GCHandle.Alloc(listener, GCHandleType.Normal);
        try
        {
            var handle = SafeCall(
                Import.New(
                    CurrentThread,
                    kind == ChangeListenerKind.SymbolsAdded ? OnSymbolsChangedDelegate : null,
                    kind == ChangeListenerKind.SymbolsRemoved ? OnSymbolsChangedDelegate : null,
                    kind == ChangeListenerKind.SubscriptionClosed ? OnNotificationDelegate : null,
                    kind == ChangeListenerKind.ConfigurationChanged ? OnNotificationDelegate : null,
                    listener._userData,
                    out var nativeHandle),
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
    /// Stops the notifications: a callback that starts after this call returns at once.
    /// </summary>
    public void Deactivate() =>
        _active = false;

    /// <summary>
    /// Deactivates the listener, releases the native listener and then frees the user data.
    /// Call it once, after the listener is removed from the subscription or the subscription is closed.
    /// It may be called from a callback of this listener: the SDK does not wait for the call on the releasing thread.
    /// If the native release fails, the user data is kept (leaked) so that a late callback cannot see a freed handle.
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

    private static void Notify(GCHandle userData, nint symbols, bool hasSymbols)
    {
        try
        {
            if (!userData.IsAllocated || userData.Target is not ChangeListenerHandle { _active: true } listener)
            {
                return;
            }

            listener._notify(hasSymbols ? SymbolMarshaler.CopyListToManaged(symbols) : null);
        }
        catch (Exception e)
        {
            Log.Error("Exception in a subscription change handler", e);
        }
    }

    private static void OnSymbolsChanged(nint thread, nint symbols, GCHandle userData) =>
        Notify(userData, symbols, true);

    private static void OnNotification(nint thread, GCHandle userData) =>
        Notify(userData, 0, false);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ObservableSubscriptionChangeListener_newWithConfigurationChanged")]
        public static extern int New(
            nint thread,
            SymbolsChangedFunc? symbolsAdded,
            SymbolsChangedFunc? symbolsRemoved,
            NotificationFunc? subscriptionClosed,
            NotificationFunc? configurationChanged,
            GCHandle userData,
            out nint listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }
}
