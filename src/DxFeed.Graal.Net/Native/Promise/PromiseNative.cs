// <copyright file="PromiseNative.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Promise;

/// <summary>
/// The functions of the Java <c>com.dxfeed.promise.Promise</c> class that the async requests of the feed use
/// (<c>dxfg_v4_Promise_*</c> of <c>"dxfg_v4_feed.h"</c>).
/// <br/>
/// A promise is a raw pointer (<c>dxfg_promise_t*</c>) here, not a <see cref="System.Runtime.InteropServices.SafeHandle"/>:
/// the SDK requires the pointer to stay valid until the <c>whenDone</c> handler has been called, so only
/// <see cref="PromiseAwaiter"/> decides when it is released, never a finalizer.
/// Every function takes the isolate thread explicitly, because the handler calls them with the thread it receives.
/// <br/>
/// One native handler (<c>dxfg_v4_PromiseHandler_new</c>) serves all the promises: it is a listener of the native
/// library, so it can be stopped, and no promise calls into an unloaded application domain.
/// The promises that it has not been called for are kept in <see cref="Pending"/>;
/// <see cref="StopAndCompletePending"/> calls their handlers instead.
/// </summary>
internal static unsafe class PromiseNative
{
    // Referenced for the life of the process: the native handler is never released and calls it.
    private static readonly HandlerFunc OnDoneFunction = OnDone;

    /// <summary>
    /// Guards the creation and the stop of the native handler: <see cref="_handler"/> and
    /// <see cref="_isHandlerStopped"/>. It is not held while the native library may call or wait for a handler.
    /// </summary>
    private static readonly object HandlerLock = new();

    /// <summary>
    /// The handlers that have not been called, by the pointer of the promise, which is valid until then.
    /// </summary>
    private static readonly ConcurrentDictionary<nint, (HandlerFunc Handler, nint UserData)> Pending = new();

    /// <summary>
    /// The native handler (<c>dxfg_v4_promise_handler_t*</c>), or <c>0</c> until the first request.
    /// </summary>
    private static nint _handler;

    /// <summary>
    /// Whether the native handler is stopped for the shutdown of the native library, or is about to be.
    /// </summary>
    private static volatile bool _isHandlerStopped;

    /// <summary>
    /// The handler of a promise (<c>dxfg_v4_promise_handler_function</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the thread that calls the handler.</param>
    /// <param name="promise">The pointer that was passed to <c>whenDone</c>.</param>
    /// <param name="userData">The user data that was passed to <c>whenDone</c>.</param>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void HandlerFunc(nint thread, nint promise, nint userData);

    /// <summary>
    /// Gets the functions of this class that <see cref="PromiseAwaiter"/> calls, as an
    /// <see cref="IPromiseOperations"/>.
    /// </summary>
    public static IPromiseOperations Operations { get; } = new NativeOperations();

    /// <summary>
    /// Adds a handler that is called exactly once when the promise is done; by the calling thread before this
    /// function returns if the promise is already done. After the shutdown of the native library a promise that is not
    /// done is cancelled, and the calling thread calls the handler.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <param name="handler">The handler; it must stay reachable until it is called.</param>
    /// <param name="userData">The user data passed to the handler.</param>
    /// <returns>The status of the native call (negative on error, the exception is stored in the thread).</returns>
    public static int WhenDone(nint thread, nint promise, HandlerFunc handler, nint userData)
    {
        lock (HandlerLock)
        {
            if (_handler == 0 && !_isHandlerStopped)
            {
                var newStatus = Import.HandlerNew(thread, OnDoneFunction, 0, out var newHandler);
                if (newStatus < 0)
                {
                    return newStatus;
                }

                _handler = newHandler;
            }
        }

        Pending[promise] = (handler, userData);
        if (!_isHandlerStopped)
        {
            var status = Import.WhenDoneWithHandler(thread, promise, _handler);

            // If the entry is not there, the handler has been called by a concurrent stop: the addition has succeeded.
            if (status < 0 && Pending.TryRemove(promise, out _))
            {
                return status;
            }
        }

        if (_isHandlerStopped)
        {
            CompletePending(thread, promise);
        }

        return 0;
    }

    /// <summary>
    /// Stops the native handler, cancels the promises that are not done and calls the handlers that the native library
    /// has not called. Called before the shutdown of the native library: the shutdown stops all its listeners at once,
    /// this handler too, and then waits for their calls in progress. A listener that waits for the task of a request
    /// would wait forever, and the shutdown with it.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    public static void StopAndCompletePending(nint thread)
    {
        nint handler;
        lock (HandlerLock)
        {
            _isHandlerStopped = true;
            handler = _handler;
        }

        // It waits only for the calls of OnDone in progress, which run no code of the application.
        // A failure is not possible for a valid handle, and the shutdown stops the handler anyway.
        if (handler != 0)
        {
            _ = TryCall(Import.Deactivate(thread, handler));
        }

        foreach (var promise in Pending.Keys)
        {
            CompletePending(thread, promise);
        }
    }

    /// <summary>
    /// Cancels the promise; does nothing if it is already done.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static void Cancel(nint thread, nint promise) =>
        SafeCallOnThread(thread, Import.Cancel(thread, promise));

    /// <summary>
    /// Tells whether the promise has completed normally, with a result.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <returns><c>true</c> if the promise has a result.</returns>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static bool HasResult(nint thread, nint promise) =>
        SafeCallOnThread(thread, Import.HasResult(thread, promise, out var hasResult), hasResult) != 0;

    /// <summary>
    /// Returns the exception of a promise that completed exceptionally or was cancelled.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <returns>The exception, or <c>null</c> if the promise has no exception.</returns>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static JavaException? GetException(nint thread, nint promise)
    {
        SafeCallOnThread(thread, Import.GetException(thread, promise, out var exception));
        return JavaExceptionHandle.TakeException(thread, exception);
    }

    /// <summary>
    /// Returns the result of a completed promise of an event (<c>dxfg_promise_event_t</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <typeparam name="T">The type of the event.</typeparam>
    /// <returns>The new managed event.</returns>
    /// <exception cref="JavaException">If the native call failed or the promise has no result.</exception>
    public static T GetEventResult<T>(nint thread, nint promise)
        where T : IEventType
    {
        SafeCallOnThread(thread, Import.GetEventResult(thread, promise, out var nativeEvent));
        if (nativeEvent == null)
        {
            throw new JavaException("The promise has no result", null, null);
        }

        return EventMapper.TakeEvent<T>(thread, nativeEvent);
    }

    /// <summary>
    /// Returns the result of a completed promise of a list of events (<c>dxfg_promise_events_t</c>).
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <typeparam name="T">The type of the events.</typeparam>
    /// <returns>The new list of the managed events.</returns>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static List<T> GetEventListResult<T>(nint thread, nint promise)
        where T : IEventType
    {
        SafeCallOnThread(thread, Import.GetEventListResult(thread, promise, out var nativeEvents));
        return EventMapper.TakeList<T>(thread, nativeEvents);
    }

    /// <summary>
    /// Releases the handle of a promise that a request returned.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static void Release(nint thread, nint promise) =>
        SafeCallOnThread(thread, Import.Release(thread, promise));

    /// <summary>
    /// Releases a list of promises that a request returned (<c>dxfg_promise_list</c>), with every promise handle in it.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promises">The list.</param>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static void ReleaseList(nint thread, ListNative<JavaObjectHandle>* promises) =>
        SafeCallOnThread(thread, Import.ReleaseList(thread, promises));

    private static void OnDone(nint thread, nint promise, nint userData)
    {
        if (Pending.TryRemove(promise, out var pending))
        {
            pending.Handler(thread, promise, pending.UserData);
        }
    }

    private static void CompletePending(nint thread, nint promise)
    {
        // The promise is valid: its request releases it only after the handler.
        if (!Pending.TryRemove(promise, out var pending))
        {
            return;
        }

        try
        {
            Cancel(thread, promise);
        }
        catch (Exception e)
        {
            Log.Error("Exception when a promise is cancelled after the shutdown", e);
        }

        pending.Handler(thread, promise, pending.UserData);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_PromiseHandler_new")]
        public static extern int HandlerNew(nint thread, HandlerFunc function, nint userData, out nint handler);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_NativeListener_deactivate")]
        public static extern int Deactivate(nint thread, nint handler);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Promise_whenDoneWithHandler")]
        public static extern int WhenDoneWithHandler(nint thread, nint promise, nint handler);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Promise_cancel")]
        public static extern int Cancel(nint thread, nint promise);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Promise_hasResult")]
        public static extern int HasResult(nint thread, nint promise, out int hasResult);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Promise_getException")]
        public static extern int GetException(nint thread, nint promise, out nint exception);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Promise_EventType_getResult")]
        public static extern int GetEventResult(nint thread, nint promise, out EventTypeNative* nativeEvent);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Promise_List_EventType_getResult")]
        public static extern int GetEventListResult(
            nint thread,
            nint promise,
            out ListNative<EventTypeNative>* nativeEvents);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint promise);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_promise_list_release")]
        public static extern int ReleaseList(nint thread, ListNative<JavaObjectHandle>* promises);
    }

    private sealed class NativeOperations : IPromiseOperations
    {
        public int WhenDone(nint thread, nint promise, HandlerFunc handler, nint userData) =>
            PromiseNative.WhenDone(thread, promise, handler, userData);

        public void Cancel(nint thread, nint promise) =>
            PromiseNative.Cancel(thread, promise);

        public bool HasResult(nint thread, nint promise) =>
            PromiseNative.HasResult(thread, promise);

        public JavaException? GetException(nint thread, nint promise) =>
            PromiseNative.GetException(thread, promise);
    }
}
