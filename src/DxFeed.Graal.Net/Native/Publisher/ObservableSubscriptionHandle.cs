// <copyright file="ObservableSubscriptionHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Subscription;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Publisher;

/// <summary>
/// The observable subscription of a publisher (<c>dxfg_v4_observable_subscription_t</c>), returned by
/// <see cref="DXPublisherHandle.GetSubscription"/>. Released by <c>dxfg_v4_JavaObjectHandler_release</c>.
/// <br/>
/// Do not put instances in hashed collections or compare them: <see cref="JavaHandle"/> implements
/// <see cref="object.GetHashCode"/> and <see cref="object.Equals(object)"/> with native calls.
/// </summary>
internal sealed class ObservableSubscriptionHandle : JavaHandle
{
    /// <summary>
    /// Checks whether the subscription is closed (<c>dxfg_v4_ObservableSubscription_isClosed</c>).
    /// </summary>
    /// <returns><c>true</c> if the subscription is closed.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public bool IsSubscriptionClosed() =>
        SafeCall(Import.IsClosed(CurrentThread, this, out var closed), closed) != 0;

    /// <summary>
    /// Adds the change listener (<c>dxfg_v4_ObservableSubscription_addChangeListener</c>). If the subscription is
    /// open, the SDK notifies the listener of the current symbols before the call returns.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void AddChangeListener(ChangeListenerHandle listener) =>
        SafeCall(Import.AddChangeListener(CurrentThread, this, listener));

    /// <summary>
    /// Removes the change listener (<c>dxfg_v4_ObservableSubscription_removeChangeListener</c>). The SDK calls the
    /// <c>subscriptionClosed</c> function of a removed listener before the call returns.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ErrorHandling.JavaException">If the native call failed.</exception>
    public void RemoveChangeListener(ChangeListenerHandle listener) =>
        SafeCall(Import.RemoveChangeListener(CurrentThread, this, listener));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ObservableSubscription_isClosed")]
        public static extern int IsClosed(
            nint thread,
            ObservableSubscriptionHandle subscription,
            out int closed);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ObservableSubscription_addChangeListener")]
        public static extern int AddChangeListener(
            nint thread,
            ObservableSubscriptionHandle subscription,
            ChangeListenerHandle listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_ObservableSubscription_removeChangeListener")]
        public static extern int RemoveChangeListener(
            nint thread,
            ObservableSubscriptionHandle subscription,
            ChangeListenerHandle listener);
    }
}
