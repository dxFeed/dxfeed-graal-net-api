// <copyright file="SignalHandlersTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks what the signal handlers of the tool decide for each signal, without sending one: the child-process tests
/// cannot tell a second signal that took the default action from one that was swallowed after the run had ended.
/// </summary>
[TestFixture]
public class SignalHandlersTest
{
    [Test]
    public void TheFirstSignalStopsTheRunAndCancelsTheDefaultAction()
    {
        using var stop = new NetTestStop();
        using var handlers = new NetTestTool.SignalHandlers(stop);
        Assert.Multiple(() =>
        {
            Assert.That(handlers.First(), Is.True);
            Assert.That(stop.IsRequested, Is.True);
            Assert.That(stop.IsSignalled, Is.True);
        });
    }

    [Test]
    public void LaterSignalsLeaveTheDefaultActionToEndTheProcess()
    {
        using var stop = new NetTestStop();
        using var handlers = new NetTestTool.SignalHandlers(stop);
        handlers.First();
        Assert.Multiple(() =>
        {
            Assert.That(handlers.First(), Is.False);
            Assert.That(handlers.First(), Is.False);
        });
    }

    [Test]
    public void SignalsFromManyThreadsCancelTheDefaultActionOnce()
    {
        using var stop = new NetTestStop();
        using var handlers = new NetTestTool.SignalHandlers(stop);
        var cancelled = 0;
        Parallel.For(0, 64, _ =>
        {
            if (handlers.First())
            {
                Interlocked.Increment(ref cancelled);
            }
        });
        Assert.That(cancelled, Is.EqualTo(1));
    }
}

#endif
