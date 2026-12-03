// <copyright file="CountingLoginNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Auth;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// The native login operations of the loaded library that count their calls, so a test sees what the data flow of a
/// connection does not show: the answers that reach the library, the fail at finalization and the releases.
/// </summary>
internal sealed class CountingLoginNative : ILoginNative
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly LoginNative _native = LoginNative.Default;
    private int _newHandlers;
    private int _setTokens;
    private int _completes;
    private int _fails;
    private int _releasedHandlers;
    private int _releasedRequests;

    public int NewHandlers => Volatile.Read(ref _newHandlers);

    public int SetTokens => Volatile.Read(ref _setTokens);

    public int Completes => Volatile.Read(ref _completes);

    public int Fails => Volatile.Read(ref _fails);

    public int Answers => Completes + Fails;

    public int ReleasedHandlers => Volatile.Read(ref _releasedHandlers);

    public int ReleasedRequests => Volatile.Read(ref _releasedRequests);

    /// <summary>
    /// Gets the messages of the fails that reached the library, in order.
    /// </summary>
    public ConcurrentQueue<string?> FailMessages { get; } = new();

    public nint NewHandler(
        nint thread,
        string name,
        AuthTokenHandle? initialToken,
        LoginHandlerFunc function,
        GCHandle userData)
    {
        var handler = _native.NewHandler(thread, name, initialToken, function, userData);
        Interlocked.Increment(ref _newHandlers);
        return handler;
    }

    public void SetToken(nint thread, nint handler, AuthTokenHandle? token)
    {
        _native.SetToken(thread, handler, token);
        Interlocked.Increment(ref _setTokens);
    }

    public void Complete(nint thread, nint request, AuthTokenHandle token)
    {
        _native.Complete(thread, request, token);
        Interlocked.Increment(ref _completes);
    }

    public void Fail(nint thread, nint request, string? message)
    {
        _native.Fail(thread, request, message);
        FailMessages.Enqueue(message);
        Interlocked.Increment(ref _fails);
    }

    public void ReleaseHandler(nint thread, nint handler)
    {
        _native.ReleaseHandler(thread, handler);
        Interlocked.Increment(ref _releasedHandlers);
    }

    public void ReleaseRequest(nint thread, nint request)
    {
        _native.ReleaseRequest(thread, request);
        Interlocked.Increment(ref _releasedRequests);
    }

    /// <summary>
    /// Runs full collections with the finalizers until the condition holds; fails the test after the timeout.
    /// </summary>
    /// <param name="condition">The condition over the counts.</param>
    /// <param name="what">What the test waits for, for the message of the failure.</param>
    public void CollectUntil(Func<CountingLoginNative, bool> condition, string what)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition(this))
        {
            Assert.That(stopwatch.Elapsed, Is.LessThan(Timeout), $"Timed out waiting for {what}");
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Thread.Sleep(20);
        }
    }

    /// <summary>
    /// Waits until the condition holds, without collections; fails the test after the timeout.
    /// </summary>
    /// <param name="condition">The condition over the counts.</param>
    /// <param name="what">What the test waits for, for the message of the failure.</param>
    public void WaitUntil(Func<CountingLoginNative, bool> condition, string what)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition(this))
        {
            Assert.That(stopwatch.Elapsed, Is.LessThan(Timeout), $"Timed out waiting for {what}");
            Thread.Sleep(20);
        }
    }
}
