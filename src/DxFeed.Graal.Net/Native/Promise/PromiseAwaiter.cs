// <copyright file="PromiseAwaiter.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Promise;

/// <summary>
/// Turns native promises of the feed requests into tasks, completed by <c>dxfg_v4_Promise_whenDone</c> handlers
/// instead of polling.
/// <br/>
/// The awaiter owns the native promises it is given: a single promise handle, or a list of promises
/// (<c>dxfg_promise_list</c>) whose release also releases every promise in it. The SDK requires a promise pointer to
/// stay valid until its handler has been called, and the token may cancel the promises until the awaiting side has
/// disposed its registration. So the request counts its parties (one per registered handler, plus the awaiting side)
/// and the last one to leave releases the handle or the list, exactly once: a handler with the thread it received,
/// the awaiting side with its current thread. A handler may release the promise it was called for: the SDK does not
/// use the pointer after the handler returns.
/// <br/>
/// The handlers of the feed promises run on the executor of the endpoint. With an executor that never runs its tasks
/// (an <see cref="Executors.InPlaceExecutor"/> that is not pumped) a task completes only by its token; the handler that
/// has not run keeps the promise and its user data until the executor runs it. The close of the endpoint cancels the
/// promises of the time series requests, but not the others (as in the C++ API), and the handlers of the promises
/// cancelled after the close may never run: then the promise handle and the user data stay allocated.
/// <br/>
/// The SDK also skips a handler called from a task of a closed event queue (<c>EventQueue</c> runs those tasks in
/// <c>NativeListener.runMuted</c>); then the promise handle and the user data stay allocated too. This API does not
/// use event queues, so that happens only at the teardown of the runtime.
/// </summary>
internal static class PromiseAwaiter
{
    private static readonly PromiseNative.HandlerFunc OnPromiseDoneDelegate = OnPromiseDone;

    /// <summary>
    /// The function that reads the result of a completed promise with the given isolate thread.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="promise">The promise.</param>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <returns>The result.</returns>
    internal delegate T ResultReader<out T>(nint thread, nint promise);

    /// <summary>
    /// A promise of a request, the user data of its handler.
    /// </summary>
    private interface IElement
    {
        /// <summary>
        /// Reads the outcome of the promise, passes it to the request and leaves the request.
        /// </summary>
        /// <param name="thread">The isolate thread the handler received.</param>
        void Complete(nint thread);
    }

    /// <summary>
    /// Awaits a promise of an event and releases its handle.
    /// </summary>
    /// <param name="promise">The promise (<c>dxfg_promise_event_t*</c>); the awaiter takes its ownership.</param>
    /// <param name="token">The token that cancels the promise and the task.</param>
    /// <typeparam name="T">The type of the event.</typeparam>
    /// <returns>The task of the event.</returns>
    public static async Task<T> AwaitEventAsync<T>(nint promise, CancellationToken token)
        where T : IEventType
    {
        var results = await AwaitAsync(
                PromiseNative.Operations,
                new[] { promise },
                PromiseNative.GetEventResult<T>,
                thread => PromiseNative.Release(thread, promise),
                token)
            .ConfigureAwait(false);
        return results[0];
    }

    /// <summary>
    /// Awaits a promise of a list of events and releases its handle.
    /// </summary>
    /// <param name="promise">The promise (<c>dxfg_promise_events_t*</c>); the awaiter takes its ownership.</param>
    /// <param name="token">The token that cancels the promise and the task.</param>
    /// <typeparam name="T">The type of the events.</typeparam>
    /// <returns>The task of the events.</returns>
    public static async Task<List<T>> AwaitEventListAsync<T>(nint promise, CancellationToken token)
        where T : IEventType
    {
        var results = await AwaitAsync(
                PromiseNative.Operations,
                new[] { promise },
                PromiseNative.GetEventListResult<T>,
                thread => PromiseNative.Release(thread, promise),
                token)
            .ConfigureAwait(false);
        return results[0];
    }

    /// <summary>
    /// Awaits every promise of a list of promises of events and releases the list.
    /// The task fails with the first failure, and then the other promises are cancelled.
    /// </summary>
    /// <param name="promises">The list (<c>dxfg_promise_list*</c>); the awaiter takes its ownership.</param>
    /// <param name="token">The token that cancels the promises and the task.</param>
    /// <typeparam name="T">The type of the events.</typeparam>
    /// <returns>The task of the events, in the order of the list.</returns>
    public static unsafe Task<T[]> AwaitEventsAsync<T>(ListNative<JavaObjectHandle>* promises, CancellationToken token)
        where T : IEventType
    {
        var elements = new nint[promises->Size];
        for (var i = 0; i < elements.Length; ++i)
        {
            elements[i] = (nint)promises->Elements[i];
        }

        var list = (nint)promises;
        return AwaitAsync(
            PromiseNative.Operations,
            elements,
            PromiseNative.GetEventResult<T>,
            thread => PromiseNative.ReleaseList(thread, (ListNative<JavaObjectHandle>*)list),
            token);
    }

    /// <summary>
    /// Awaits every promise, then releases them with <paramref name="release"/>, exactly once, when the handlers of all
    /// the promises have run and the awaiting side has left. The task fails with the first failure, and then the other
    /// promises are cancelled; the token cancels the task at once, and then every promise.
    /// </summary>
    /// <param name="operations">The promise functions.</param>
    /// <param name="promises">The promises; the awaiter takes their ownership.</param>
    /// <param name="readResult">Reads the result of a promise that has one.</param>
    /// <param name="release">Releases the promises; called once, with the isolate thread of the caller.</param>
    /// <param name="token">The token that cancels the promises and the task.</param>
    /// <typeparam name="T">The type of the result of a promise.</typeparam>
    /// <returns>The task of the results, in the order of the promises.</returns>
    internal static async Task<T[]> AwaitAsync<T>(
        IPromiseOperations operations,
        nint[] promises,
        ResultReader<T> readResult,
        Action<nint> release,
        CancellationToken token)
    {
        var request = new Request<T>(operations, promises, readResult, release);
        try
        {
            request.AddHandlers(IsolateThread.CurrentThread);
            using (token.Register(request.CancelByToken, token))
            {
                return await request.Task.ConfigureAwait(false);
            }
        }
        finally
        {
            // After a failure the other promises are not needed; a promise that is done ignores the cancellation.
            if (request.Task.Status != TaskStatus.RanToCompletion)
            {
                request.TryCancelAll();
            }

            request.Leave(IsolateThread.CurrentThread);
        }
    }

    private static void OnPromiseDone(nint thread, nint promise, nint userData)
    {
        try
        {
            var handle = GCHandle.FromIntPtr(userData);
            var element = (IElement)handle.Target!;
            handle.Free();
            element.Complete(thread);
        }
        catch (Exception e)
        {
            // ToDo Add log entry.
            Console.Error.WriteLine($"Exception in a promise handler: {e}");
        }
    }

    /// <summary>
    /// The state of one request: its promises, its task and the count of the parties that use the native memory.
    /// </summary>
    /// <typeparam name="T">The type of the result of a promise.</typeparam>
    private sealed class Request<T>
    {
        private readonly IPromiseOperations _operations;
        private readonly nint[] _promises;
        private readonly ResultReader<T> _readResult;
        private readonly Action<nint> _release;
        private readonly T[] _results;
        private readonly TaskCompletionSource<T[]> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _parties;
        private int _remaining;

        public Request(IPromiseOperations operations, nint[] promises, ResultReader<T> readResult, Action<nint> release)
        {
            _operations = operations;
            _promises = promises;
            _readResult = readResult;
            _release = release;
            _results = new T[promises.Length];
            _parties = promises.Length + 1; // The handlers and the awaiting side.
            _remaining = promises.Length;
            if (promises.Length == 0)
            {
                _completion.SetResult(_results);
            }
        }

        public Task<T[]> Task =>
            _completion.Task;

        /// <summary>
        /// Adds a handler to every promise. If an addition fails, the task fails, and the handlers that were not added
        /// leave the request at once.
        /// </summary>
        /// <param name="thread">The isolate thread of the calling thread.</param>
        public void AddHandlers(nint thread)
        {
            for (var i = 0; i < _promises.Length; ++i)
            {
                var userData = GCHandle.Alloc(new Element(this, i), GCHandleType.Normal);
                var status = _operations.WhenDone(
                    thread,
                    _promises[i],
                    OnPromiseDoneDelegate,
                    GCHandle.ToIntPtr(userData));
                if (status >= 0)
                {
                    continue;
                }

                // The handler is not added and is never called.
                userData.Free();
                try
                {
                    JavaExceptionHandle.ThrowIfJavaThreadExceptionExists(thread);
                    _completion.TrySetException(new JavaException("Failed to add a promise handler", null, null));
                }
                catch (Exception e)
                {
                    _completion.TrySetException(e);
                }

                for (var j = i; j < _promises.Length; ++j)
                {
                    Leave(thread);
                }

                return;
            }
        }

        /// <summary>
        /// Cancels the task, then every promise. Called on the thread that cancels the token. The task is cancelled
        /// first: a promise cancelled here may call its handler at once, which would fail the task otherwise.
        /// </summary>
        /// <param name="state">The token.</param>
        public void CancelByToken(object? state)
        {
            _completion.TrySetCanceled((CancellationToken)state!);
            TryCancelAll();
        }

        /// <summary>
        /// Cancels every promise that is not done; an exception is written to <see cref="Console.Error"/>, and the
        /// other promises are cancelled nonetheless.
        /// Called by the awaiting side before it leaves, or by the token callback, which the awaiting side waits for
        /// when it disposes the registration: so the native memory is valid.
        /// </summary>
        public void TryCancelAll()
        {
            nint thread;
            try
            {
                thread = IsolateThread.CurrentThread;
            }
            catch (Exception e)
            {
                // ToDo Add log entry.
                Console.Error.WriteLine($"Exception when the promises are cancelled: {e}");
                return;
            }

            foreach (var promise in _promises)
            {
                try
                {
                    _operations.Cancel(thread, promise);
                }
                catch (Exception e)
                {
                    // ToDo Add log entry.
                    Console.Error.WriteLine($"Exception when a promise is cancelled: {e}");
                }
            }
        }

        /// <summary>
        /// Leaves the request: the last party releases the native memory.
        /// </summary>
        /// <param name="thread">The isolate thread of the calling thread.</param>
        public void Leave(nint thread)
        {
            if (Interlocked.Decrement(ref _parties) != 0)
            {
                return;
            }

            try
            {
                _release(thread);
            }
            catch (Exception e)
            {
                // ToDo Add log entry.
                Console.Error.WriteLine($"Exception when a promise is released: {e}");
            }
        }

        private void Complete(int index, nint thread)
        {
            try
            {
                var promise = _promises[index];
                if (!_operations.HasResult(thread, promise))
                {
                    // Failed, or cancelled: by the token (the task is cancelled already), after another failure (the
                    // task has failed already), or by the close of the endpoint.
                    _completion.TrySetException(
                        _operations.GetException(thread, promise)
                        ?? new JavaException("The promise has neither a result nor an exception", null, null));
                    return;
                }

                _results[index] = _readResult(thread, promise);
                if (Interlocked.Decrement(ref _remaining) == 0)
                {
                    _completion.TrySetResult(_results);
                }
            }
            catch (Exception e)
            {
                _completion.TrySetException(e);
            }
            finally
            {
                Leave(thread);
            }
        }

        private sealed class Element : IElement
        {
            private readonly Request<T> _request;
            private readonly int _index;

            public Element(Request<T> request, int index)
            {
                _request = request;
                _index = index;
            }

            public void Complete(nint thread) =>
                _request.Complete(_index, thread);
        }
    }
}
