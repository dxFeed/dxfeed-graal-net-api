// <copyright file="IPromiseOperations.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Native.Promise;

/// <summary>
/// The promise functions that <see cref="PromiseAwaiter"/> calls: <see cref="PromiseNative.Operations"/> in the
/// library, a fake in the tests of the awaiter.
/// </summary>
internal interface IPromiseOperations
{
    /// <summary>
    /// Adds a handler that is called exactly once when the promise is done (see <see cref="PromiseNative.WhenDone"/>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <param name="handler">The handler; it must stay reachable until it is called.</param>
    /// <param name="userData">The user data passed to the handler.</param>
    /// <returns>The status of the call (negative on error, the exception is stored in the thread).</returns>
    int WhenDone(nint thread, nint promise, PromiseNative.HandlerFunc handler, nint userData);

    /// <summary>
    /// Cancels the promise; does nothing if it is already done.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <exception cref="JavaException">If the call failed.</exception>
    void Cancel(nint thread, nint promise);

    /// <summary>
    /// Tells whether the promise has completed normally, with a result.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <returns><c>true</c> if the promise has a result.</returns>
    /// <exception cref="JavaException">If the call failed.</exception>
    bool HasResult(nint thread, nint promise);

    /// <summary>
    /// Returns the exception of a promise that completed exceptionally or was cancelled.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <returns>The exception, or <c>null</c> if the promise has no exception.</returns>
    /// <exception cref="JavaException">If the call failed.</exception>
    JavaException? GetException(nint thread, nint promise);
}
