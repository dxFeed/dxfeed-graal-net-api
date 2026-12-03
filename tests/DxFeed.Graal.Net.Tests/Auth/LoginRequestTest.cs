// <copyright file="LoginRequestTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Native.Auth;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// Checks the answers of real login requests through the counting native operations: a feed endpoint connects through
/// a login handler to a loopback publisher that requires a login, so the server asks the handler for a token.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LoginRequestTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private LoginLoopback _loopback = null!;
    private CountingLoginNative _native = null!;

    [SetUp]
    public void SetUp()
    {
        _native = new CountingLoginNative();
        _loopback = new LoginLoopback();
    }

    [TearDown]
    public void TearDown() =>
        _loopback.Dispose();

    [Test]
    public void CompleteThenFailIsOneNativeAnswer()
    {
        var requests = new BlockingCollection<LoginRequest>();
        using var handler = new LoginHandler((request, _) => requests.Add(request), null, _native);
        _loopback.ConnectFeed(handler);
        var request = Take(requests);

        request.Complete(LoginLoopback.ValidToken());
        Assert.DoesNotThrow(() => request.Fail("a later fail"));
        Assert.DoesNotThrow(() => request.Complete(LoginLoopback.ValidToken()));

        Assert.Multiple(() =>
        {
            Assert.That(_native.Completes, Is.EqualTo(1));
            Assert.That(_native.Fails, Is.EqualTo(0));
        });
    }

    [Test]
    public void FailThenCompleteIsOneNativeAnswer()
    {
        var requests = new BlockingCollection<LoginRequest>();
        using var handler = new LoginHandler((request, _) => requests.Add(request), null, _native);
        _loopback.ConnectFeed(handler);
        var request = Take(requests);

        request.Fail("no token");
        Assert.DoesNotThrow(() => request.Complete(LoginLoopback.ValidToken()));
        Assert.DoesNotThrow(() => request.Fail(null));

        Assert.Multiple(() =>
        {
            Assert.That(_native.Fails, Is.EqualTo(1));
            Assert.That(_native.Completes, Is.EqualTo(0));
            Assert.That(_native.FailMessages, Is.EqualTo(new[] { "no token" }));
        });
    }

    [Test]
    public void EightThreadsThatAnswerAtOnceMakeOneNativeAnswer()
    {
        var requests = new BlockingCollection<LoginRequest>();
        using var handler = new LoginHandler((request, _) => requests.Add(request), null, _native);
        _loopback.ConnectFeed(handler);
        var request = Take(requests);
        var token = LoginLoopback.ValidToken();
        using var start = new Barrier(8);
        var errors = new ConcurrentQueue<Exception>();

        var threads = Enumerable.Range(0, 8).Select(i => new Thread(() =>
        {
            try
            {
                start.SignalAndWait();
                if (i % 2 == 0)
                {
                    request.Complete(token);
                }
                else
                {
                    request.Fail("no token");
                }
            }
            catch (Exception e)
            {
                errors.Enqueue(e);
            }
        })).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.GetType().Name), Is.Empty);
            Assert.That(_native.Answers, Is.EqualTo(1));
        });
    }

    [Test]
    public void CompleteWithNullThrowsAndTheRequestIsStillFailedWhenFinalized()
    {
        var thrown = new BlockingCollection<Type>();
        using var handler = new LoginHandler(
            (request, _) =>
            {
                try
                {
                    request.Complete(null!);
                }
                catch (Exception e)
                {
                    thrown.Add(e.GetType());
                }
            },
            null,
            _native);
        _loopback.ConnectFeed(handler);

        Assert.That(
            thrown.TryTake(out var type, Timeout) ? type : null,
            Is.EqualTo(typeof(ArgumentNullException)),
            "The handler was not called or Complete(null) did not throw");
        _native.CollectUntil(n => n.ReleasedRequests >= 1, "the release of the request");
        Assert.Multiple(() =>
        {
            Assert.That(_native.Completes, Is.EqualTo(0));
            Assert.That(_native.FailMessages, Is.EqualTo(new[] { LoginRequestHandle.NotAnsweredMessage }));
            Assert.That(_native.ReleasedRequests, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnUnansweredRequestIsFailedOnceAndReleasedOnceWhenFinalized()
    {
        using var called = new ManualResetEventSlim();
        using var handler = new LoginHandler((_, _) => called.Set(), null, _native);
        _loopback.ConnectFeed(handler);

        Assert.That(called.Wait(Timeout), Is.True, "The handler was not called");
        _native.CollectUntil(n => n.ReleasedRequests >= 1, "the release of the request");
        Assert.Multiple(() =>
        {
            Assert.That(_native.FailMessages, Is.EqualTo(new[] { LoginRequestHandle.NotAnsweredMessage }));
            Assert.That(_native.ReleasedRequests, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnAnsweredRequestIsReleasedWithoutAFailWhenFinalized()
    {
        using var called = new ManualResetEventSlim();
        var token = LoginLoopback.ValidToken();
        using var handler = new LoginHandler(
            (request, _) =>
            {
                request.Complete(token);
                called.Set();
            },
            null,
            _native);
        _loopback.ConnectFeed(handler);

        Assert.That(called.Wait(Timeout), Is.True, "The handler was not called");
        _native.CollectUntil(n => n.ReleasedRequests >= 1, "the release of the request");
        Assert.Multiple(() =>
        {
            Assert.That(_native.Completes, Is.EqualTo(1));
            Assert.That(_native.Fails, Is.EqualTo(0));
            Assert.That(_native.ReleasedRequests, Is.EqualTo(1));
        });
    }

    [Test]
    public void TheReasonOfTheFirstLoginIsTheTextOfTheServer()
    {
        var reasons = new BlockingCollection<string>();
        using var handler = new LoginHandler(
            (request, reason) =>
            {
                reasons.Add(reason);
                request.Fail(null);
            },
            null,
            _native);
        _loopback.ConnectFeed(handler);

        Assert.That(
            reasons.TryTake(out var first, Timeout) ? first : null,
            Does.StartWith("LOGIN"),
            "The handler was not called or got another reason");
    }

    [Test]
    public void AnExceptionOfTheCallbackFailsTheRequestWithItsTypeNameOnly()
    {
        using var handler = new LoginHandler(
            // Typed: an untyped lambda that only throws binds to the provider overload.
            (LoginRequest _, string _) => throw new InvalidOperationException("Basic secret-text"),
            null,
            _native);
        _loopback.ConnectFeed(handler);

        _native.WaitUntil(n => n.Fails >= 1, "the fail of the request");
        Assert.That(
            _native.FailMessages,
            Is.EqualTo(new[] { "The login callback threw System.InvalidOperationException." }));
    }

    [Test]
    public void TheTokenOfTheProviderCompletesTheRequest()
    {
        var threads = new BlockingCollection<bool>();
        using var handler = new LoginHandler(
            (_, _) =>
            {
                threads.Add(Thread.CurrentThread.IsThreadPoolThread, CancellationToken.None);
                return Task.FromResult(LoginLoopback.ValidToken());
            },
            null,
            _native);
        _loopback.ConnectFeed(handler);

        _native.WaitUntil(n => n.Completes >= 1, "the answer of the request");
        Assert.Multiple(() =>
        {
            Assert.That(threads.TryTake(out var onPool, Timeout) && onPool, Is.True, "The provider ran off the pool");
            Assert.That(_native.Fails, Is.EqualTo(0));
        });
    }

    [Test]
    public void AFaultedProviderFailsTheRequestWithTheTypeNameOnly()
    {
        using var handler = new LoginHandler(
            async (_, _) =>
            {
                await Task.Yield();
                throw new TimeoutException("Bearer secret-text");
            },
            null,
            _native);
        _loopback.ConnectFeed(handler);

        _native.WaitUntil(n => n.Fails >= 1, "the fail of the request");
        Assert.That(
            _native.FailMessages,
            Is.EqualTo(new[] { "The login token provider failed with System.TimeoutException." }));
    }

    [Test]
    public void AProviderThatGivesNoTokenFailsTheRequest()
    {
        using var handler = new LoginHandler((_, _) => Task.FromResult<AuthToken>(null!), null, _native);
        _loopback.ConnectFeed(handler);

        _native.WaitUntil(n => n.Fails >= 1, "the fail of the request");
        Assert.That(_native.FailMessages, Is.EqualTo(new[] { "The login token provider gave no token." }));
    }

    private static LoginRequest Take(BlockingCollection<LoginRequest> requests)
    {
        Assert.That(requests.TryTake(out var request, Timeout), Is.True, "The handler was not called");
        return request!;
    }
}
