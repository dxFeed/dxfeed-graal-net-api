// <copyright file="ListenerHandleTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.CompilerServices;
using DxFeed.Graal.Net.Native.Endpoint;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Ipf;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The user data of the native listeners is freed by the release of their handles, not by the garbage collector of
/// Java.
/// </summary>
[TestFixture]
public class ListenerHandleTest
{
    [Test]
    public void TheReleaseOfAHandleLetsTheListenerBeCollected()
    {
        var listeners = new[]
        {
            CreateAndRelease(o => StateChangeListenerHandle.Create((_, _) => GC.KeepAlive(o))),
            CreateAndRelease(o => InstrumentProfileUpdateListenerHandle.Create(_ => GC.KeepAlive(o))),
            CreateAndRelease(o => InstrumentProfileConnectionStateListenerHandle.Create((_, _) => GC.KeepAlive(o))),
        };

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(listeners.Select(listener => listener.IsAlive), Is.All.False);
    }

    [Test]
    public void AHandleKeepsItsListener()
    {
        var (handle, listener) = Create(o => StateChangeListenerHandle.Create((_, _) => GC.KeepAlive(o)));
        using (handle)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.That(listener.IsAlive, Is.True);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndRelease(Func<object, JavaHandle> create)
    {
        var (handle, listener) = Create(create);
        handle.Dispose();
        return listener;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (JavaHandle Handle, WeakReference Listener) Create(Func<object, JavaHandle> create)
    {
        var captured = new object();
        return (create(captured), new WeakReference(captured));
    }
}
