// <copyright file="ObservableListModelHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Models;

/// <summary>
/// A handle of a live Java <c>ObservableListModel</c> of events, such as the buy or sell orders of an order book
/// model. Only the snapshot of its events is wrapped (<c>dxfg_v4_ObservableListModel_toArray</c>).
/// </summary>
internal sealed unsafe class ObservableListModelHandle : JavaHandle
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ObservableListModelHandle"/> class that owns the handle.
    /// </summary>
    /// <param name="handle">The handle the SDK returned; not zero.</param>
    public ObservableListModelHandle(IntPtr handle)
        : base(handle)
    {
    }

    /// <summary>
    /// Returns a snapshot of the events of the list (<c>dxfg_v4_ObservableListModel_toArray</c>): it does not change
    /// when the list changes.
    /// </summary>
    /// <typeparam name="T">The type of the events.</typeparam>
    /// <returns>The new list of the events.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    /// <exception cref="InvalidCastException">If an event is not a <typeparamref name="T"/>.</exception>
    public List<T> ToList<T>()
        where T : IEventType
    {
        nint thread = IsolateThread.CurrentThread;
        SafeCallOnThread(thread, Import.ToArray(thread, this, out var events));
        return EventMapper.TakeList<T>(thread, events);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ObservableListModel_toArray")]
        public static extern int ToArray(
            nint thread,
            ObservableListModelHandle list,
            out ListNative<EventTypeNative>* events);
    }
}
