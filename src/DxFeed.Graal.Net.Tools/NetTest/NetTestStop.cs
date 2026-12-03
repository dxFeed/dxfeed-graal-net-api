// <copyright file="NetTestStop.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Threading;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The stop control of a run: set once from any thread (the duration, a signal, a failure) and waited on with a
/// timeout, so that every wait of the tool wakes the moment the stop is requested. A signal handler only calls
/// <see cref="RequestBySignal"/>; it never touches the library.
/// </summary>
public sealed class NetTestStop : IDisposable
{
    private readonly ManualResetEventSlim _event = new(false);
    private int _signalled;

    /// <summary>
    /// Gets a value indicating whether the stop was requested.
    /// </summary>
    public bool IsRequested =>
        _event.IsSet;

    /// <summary>
    /// Gets a value indicating whether the stop came from a signal, which gives the status
    /// <c>stopped_by_signal</c>.
    /// </summary>
    public bool IsSignalled =>
        Volatile.Read(ref _signalled) != 0;

    /// <summary>
    /// Gets the wait handle of the stop, for waiting on it together with another handle.
    /// </summary>
    public WaitHandle WaitHandle =>
        _event.WaitHandle;

    /// <summary>
    /// Requests the stop; later calls change nothing.
    /// </summary>
    public void Request() =>
        _event.Set();

    /// <summary>
    /// Requests the stop on behalf of a signal.
    /// </summary>
    public void RequestBySignal()
    {
        // The flag first: a waiter that wakes on the event must see it.
        Volatile.Write(ref _signalled, 1);
        _event.Set();
    }

    /// <summary>
    /// Waits until the stop is requested or the timeout passes.
    /// </summary>
    /// <param name="timeout">The longest wait.</param>
    /// <returns>True when the stop was requested.</returns>
    public bool Wait(TimeSpan timeout) =>
        _event.Wait(timeout);

    /// <summary>
    /// Waits until the stop is requested.
    /// </summary>
    public void Wait() =>
        _event.Wait();

    /// <inheritdoc/>
    public void Dispose() =>
        _event.Dispose();
}
