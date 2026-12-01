// <copyright file="PromiseAwaiterTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Promise;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks the guarantees of <see cref="PromiseAwaiter"/> with fake promises: the promises are released exactly once,
/// only after every handler has run and the awaiting side has left; the first failure fails the task and cancels the
/// other promises; the token cancels the task at once and then every promise.
/// </summary>
[TestFixture]
public class PromiseAwaiterTest
{
    [Test]
    public async Task ASuccessReleasesThePromisesOnceAfterEveryHandler()
    {
        var promises = new FakePromises(3);
        var task = promises.Await(CancellationToken.None);

        promises.Complete(0, 10);
        promises.Complete(2, 30);
        Assert.That((task.IsCompleted, promises.Releases), Is.EqualTo((false, 0)));
        promises.Complete(1, 20);

        Assert.That(await task, Is.EqualTo(new[] { 10, 20, 30 }));
        promises.AssertReleasedOnce();
        Assert.That(promises.Cancelled, Is.Empty);
    }

    [Test]
    public async Task TheFirstFailureFailsTheTaskAndCancelsThePendingPromises()
    {
        var promises = new FakePromises(4);
        var task = promises.Await(CancellationToken.None);
        promises.Complete(0, 10);

        promises.Fail(2, "the first failure");

        var e = Assert.ThrowsAsync<JavaException>(async () => await task);
        Assert.That(e!.Message, Does.EndWith("the first failure"));
        await promises.WhenReleased();
        Assert.That(promises.Cancelled, Is.EquivalentTo(new[] { 1, 3 }));
        promises.AssertReleasedOnce();
    }

    [Test]
    public void TheTokenCancelsTheTaskAndEveryPromise()
    {
        var promises = new FakePromises(3);
        using var cancelSource = new CancellationTokenSource();
        var task = promises.Await(cancelSource.Token);
        promises.Complete(1, 20);

        cancelSource.Cancel();

        Assert.CatchAsync<OperationCanceledException>(async () => await task);
        Assert.That(promises.Cancelled, Is.EquivalentTo(new[] { 0, 2 }));
        promises.AssertReleasedOnce();
    }

    [Test]
    public void TheLastHandlerReleasesThePromisesWhenItRunsAfterTheAwaitingSideLeft()
    {
        // As with an InPlaceExecutor that is not pumped: the cancellation does not run the handlers.
        var promises = new FakePromises(2) { CancelRunsHandlers = false };
        using var cancelSource = new CancellationTokenSource();
        var task = promises.Await(cancelSource.Token);

        cancelSource.Cancel();

        Assert.CatchAsync<OperationCanceledException>(async () => await task);
        Assert.That(promises.Releases, Is.EqualTo(0));
        promises.RunPendingHandlers();
        promises.AssertReleasedOnce();
    }

    [Test]
    [NonParallelizable] // Swaps Console.Error.
    public async Task AFailedCancellationDoesNotSkipTheOtherPromises()
    {
        var promises = new FakePromises(4) { FailingCancel = 1 };
        var task = promises.Await(CancellationToken.None);
        var originalError = Console.Error;
        var error = new StringWriter();
        Console.SetError(error);
        try
        {
            promises.Fail(0, "failure");
            Assert.ThrowsAsync<JavaException>(async () => await task);
        }
        finally
        {
            Console.SetError(originalError);
        }

        // Promise 1 is still pending, so the promises are not released yet.
        Assert.That(
            (promises.Cancelled, error.ToString().Contains("Exception when a promise is cancelled"), promises.Releases),
            Is.EqualTo((new List<int> { 2, 3 }, true, 0)));
        promises.Complete(1, 20);
        await promises.WhenReleased();
        promises.AssertReleasedOnce();
    }

    [Test]
    public void AFailedHandlerRegistrationFailsTheTaskAndReleasesThePromisesOnce()
    {
        var promises = new FakePromises(3) { FailingWhenDone = 1 };

        var task = promises.Await(CancellationToken.None);

        Assert.ThrowsAsync<JavaException>(async () => await task);
        // Every promise is cancelled, also 1 and 2 that have no handler.
        Assert.That(promises.Cancelled, Is.EqualTo(new[] { 0, 1, 2 }));
        promises.AssertReleasedOnce();
    }

    [Test]
    public async Task AHandlerThatRunsInsideWhenDoneCompletesTheTask()
    {
        var promises = new FakePromises(2);
        promises.Complete(0, 10);
        promises.Complete(1, 20);

        Assert.That(await promises.Await(CancellationToken.None), Is.EqualTo(new[] { 10, 20 }));
        promises.AssertReleasedOnce();
    }

    /// <summary>
    /// Fake promises 1..N (the pointers) of one request: a test completes, fails or cancels them, and they record the
    /// cancellations and the releases. A handler runs on the thread that completes its promise, and once.
    /// </summary>
    private sealed class FakePromises : IPromiseOperations
    {
        private readonly object _lock = new();
        private readonly Entry[] _entries;
        private readonly List<int> _cancelled = new();
        private readonly TaskCompletionSource<bool> _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _releases;
        private bool _releasedEarly;
        private bool _usedAfterRelease;

        public FakePromises(int count)
        {
            _entries = Enumerable.Range(0, count).Select(_ => new Entry()).ToArray();
        }

        private enum State
        {
            Pending,
            Result,
            Failed,
            Cancelled,
        }

        public bool CancelRunsHandlers { get; set; } = true;

        public int? FailingCancel { get; set; }

        public int? FailingWhenDone { get; set; }

        public int Releases
        {
            get
            {
                lock (_lock)
                {
                    return _releases;
                }
            }
        }

        public List<int> Cancelled
        {
            get
            {
                lock (_lock)
                {
                    return _cancelled.OrderBy(i => i).ToList();
                }
            }
        }

        public Task<int[]> Await(CancellationToken token) =>
            PromiseAwaiter.AwaitAsync(
                this,
                Enumerable.Range(1, _entries.Length).Select(i => (nint)i).ToArray(),
                ReadResult,
                Release,
                token);

        public void Complete(int index, int value) =>
            Finish(index, State.Result, value, null);

        public void Fail(int index, string message) =>
            Finish(index, State.Failed, 0, message);

        public void RunPendingHandlers()
        {
            for (var i = 0; i < _entries.Length; ++i)
            {
                RunHandlerIfDone(i);
            }
        }

        public async Task WhenReleased()
        {
            var timeout = Task.Delay(TimeSpan.FromSeconds(10));
            Assert.That(await Task.WhenAny(_released.Task, timeout), Is.SameAs(_released.Task), "Not released");
        }

        public void AssertReleasedOnce()
        {
            lock (_lock)
            {
                Assert.That(
                    (_releases, _releasedEarly, _usedAfterRelease, _entries.All(e => !e.HasHandler || e.HandlerRan)),
                    Is.EqualTo((1, false, false, true)),
                    "(releases, released before a handler ran, used after the release, every handler ran)");
            }
        }

        public int WhenDone(nint thread, nint promise, PromiseNative.HandlerFunc handler, nint userData)
        {
            var index = Index(promise);
            if (index == FailingWhenDone)
            {
                return -1;
            }

            lock (_lock)
            {
                _entries[index].Handler = handler;
                _entries[index].UserData = userData;
            }

            RunHandlerIfDone(index);
            return 0;
        }

        public void Cancel(nint thread, nint promise)
        {
            var index = Index(promise);
            if (index == FailingCancel)
            {
                throw new JavaException("The cancellation failed", null, null);
            }

            lock (_lock)
            {
                if (_entries[index].State != State.Pending)
                {
                    return;
                }

                _entries[index].State = State.Cancelled;
                _cancelled.Add(index);
            }

            if (CancelRunsHandlers)
            {
                RunHandlerIfDone(index);
            }
        }

        public bool HasResult(nint thread, nint promise)
        {
            lock (_lock)
            {
                return _entries[Index(promise)].State == State.Result;
            }
        }

        public JavaException? GetException(nint thread, nint promise)
        {
            lock (_lock)
            {
                var entry = _entries[Index(promise)];
                return entry.State switch
                {
                    State.Failed => new JavaException(entry.Message, "java.lang.IllegalStateException", null),
                    State.Cancelled => new JavaException("cancel", "java.util.concurrent.CancellationException", null),
                    _ => null,
                };
            }
        }

        private int ReadResult(nint thread, nint promise)
        {
            lock (_lock)
            {
                return _entries[Index(promise)].Value;
            }
        }

        private void Release(nint thread)
        {
            lock (_lock)
            {
                ++_releases;
                _releasedEarly |= _entries.Any(e => e.HasHandler && !e.HandlerRan);
            }

            _released.TrySetResult(true);
        }

        private void Finish(int index, State state, int value, string? message)
        {
            lock (_lock)
            {
                Assert.That(_entries[index].State, Is.EqualTo(State.Pending));
                _entries[index].State = state;
                _entries[index].Value = value;
                _entries[index].Message = message;
            }

            RunHandlerIfDone(index);
        }

        private void RunHandlerIfDone(int index)
        {
            PromiseNative.HandlerFunc handler;
            nint userData;
            lock (_lock)
            {
                var entry = _entries[index];
                if (!entry.HasHandler || entry.HandlerRan || entry.State == State.Pending)
                {
                    return;
                }

                entry.HandlerRan = true;
                handler = entry.Handler!;
                userData = entry.UserData;
            }

            handler(0, index + 1, userData);
        }

        private int Index(nint promise)
        {
            lock (_lock)
            {
                _usedAfterRelease |= _releases > 0;
            }

            return (int)promise - 1;
        }

        private sealed class Entry
        {
            public State State { get; set; }

            public int Value { get; set; }

            public string? Message { get; set; }

            public PromiseNative.HandlerFunc? Handler { get; set; }

            public nint UserData { get; set; }

            public bool HandlerRan { get; set; }

            public bool HasHandler =>
                Handler != null;
        }
    }
}
