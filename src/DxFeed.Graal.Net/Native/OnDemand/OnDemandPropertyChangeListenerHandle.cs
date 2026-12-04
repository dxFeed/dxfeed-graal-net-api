// <copyright file="OnDemandPropertyChangeListenerHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.OnDemand;

/// <summary>
/// The native listener of the property changes of an on-demand service
/// (<c>dxfg_v4_on_demand_property_change_listener_t</c>). Each call maps the Java property name to the name of the
/// .NET property and converts the old and the new values, then passes them to the managed callback while the handle is
/// active.
/// <br/>
/// The user data of the native listener is a <see cref="GCHandle"/> to this object. It is freed by
/// <see cref="ReleaseAndFree"/> only after the native listener is released, because the release waits for the call in
/// progress and no call starts after it, so a callback never sees a freed handle.
/// <br/>
/// Do not put instances in hashed collections or compare them: <see cref="JavaHandle"/> implements
/// <see cref="object.GetHashCode"/> and <see cref="object.Equals(object)"/> with native calls.
/// </summary>
internal sealed unsafe class OnDemandPropertyChangeListenerHandle : JavaHandle
{
    private static readonly ListenerFunc OnPropertyChangeDelegate = OnPropertyChange;

    private readonly Action<string?, object?, object?> _callback;
    private GCHandle _userData;
    private volatile bool _active = true;
    private bool _released;

    private OnDemandPropertyChangeListenerHandle(Action<string?, object?, object?> callback) =>
        _callback = callback;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ListenerFunc(
        nint thread,
        nint propertyName,
        OnDemandPropertyValueNative* oldValue,
        OnDemandPropertyValueNative* newValue,
        GCHandle userData);

    /// <summary>
    /// Creates an active native listener.
    /// </summary>
    /// <param name="callback">
    /// The callback that receives the .NET property name (or <c>null</c>), the old value and the new value.
    /// It runs on a thread of the executor of the endpoint, one change at a time.
    /// </param>
    /// <returns>The created listener.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public static OnDemandPropertyChangeListenerHandle Create(Action<string?, object?, object?> callback)
    {
        var listener = new OnDemandPropertyChangeListenerHandle(callback);
        listener._userData = GCHandle.Alloc(listener, GCHandleType.Normal);
        try
        {
            var handle = SafeCall(
                Import.New(CurrentThread, OnPropertyChangeDelegate, listener._userData, out var nativeHandle),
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
    /// Stops the notifications: a call that starts after this one returns at once.
    /// </summary>
    public void Deactivate() =>
        _active = false;

    /// <summary>
    /// Deactivates the listener, releases the native listener and then frees the user data.
    /// Call it once, after the listener is removed from the service.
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

    /// <summary>
    /// Maps the name of a property of the Java <c>OnDemandService</c> to the name of the .NET property.
    /// An unknown name and <c>null</c> are returned unchanged.
    /// </summary>
    /// <param name="javaName">The Java property name.</param>
    /// <returns>The .NET property name.</returns>
    internal static string? ToPropertyName(string? javaName) =>
        javaName switch
        {
            "replaySupported" => nameof(OnDemandService.IsReplaySupported),
            "replay" => nameof(OnDemandService.IsReplay),
            "clear" => nameof(OnDemandService.IsClear),
            "speed" => nameof(OnDemandService.Speed),
            "time" => nameof(OnDemandService.Time),
            _ => javaName,
        };

    /// <summary>
    /// Converts a native property value to a <see cref="bool"/>, a <see cref="double"/>,
    /// a <see cref="DateTimeOffset"/> or <c>null</c> (for a null value and a value of an unknown kind).
    /// </summary>
    /// <param name="value">The native value.</param>
    /// <returns>The converted value.</returns>
    internal static object? ToValue(in OnDemandPropertyValueNative value) =>
        value.Kind switch
        {
            OnDemandPropertyValueNative.KindBoolean => value.BooleanValue != 0,
            OnDemandPropertyValueNative.KindDouble => value.DoubleValue,
            OnDemandPropertyValueNative.KindTime => TimeUtil.ToDateTimeOffset(value.TimeValue),
            _ => null,
        };

    /// <summary>
    /// Writes an exception thrown by a handler to the standard error output: its type and stack frames only, because
    /// the message, and the messages of the causes of a <see cref="ErrorHandling.JavaException"/>, may carry user data.
    /// It never throws.
    /// </summary>
    /// <param name="e">The exception.</param>
    internal static void ReportHandlerException(Exception e) =>
        LoginErrors.Write("Exception in an on-demand service property change handler", e);

    /// <inheritdoc/>
    protected override void Release()
    {
        SafeCall(Import.Release(CurrentThread, handle));
        _released = true;
    }

    private static void OnPropertyChange(
        nint thread,
        nint propertyName,
        OnDemandPropertyValueNative* oldValue,
        OnDemandPropertyValueNative* newValue,
        GCHandle userData)
    {
        try
        {
            if (!userData.IsAllocated ||
                userData.Target is not OnDemandPropertyChangeListenerHandle { _active: true } self)
            {
                return;
            }

            var name = ToPropertyName(Utf8StringMarshaler.PtrToStringUTF8(propertyName));
            var oldObject = oldValue == null ? null : ToValue(*oldValue);
            var newObject = newValue == null ? null : ToValue(*newValue);
            self._callback(name, oldObject, newObject);
        }
        catch (Exception e)
        {
            ReportHandlerException(e);
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_OnDemandPropertyChangeListener_new")]
        public static extern int New(
            nint thread,
            ListenerFunc listenerFunc,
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
