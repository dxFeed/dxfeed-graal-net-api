// <copyright file="LoginHandlerLoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Auth;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// Checks the login handler end to end over QTP connections to a loopback publisher that requires a login.
/// No message of these tests formats a token: tokens are compared through <see cref="AuthToken.HttpAuthorization"/>
/// in conditions only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LoginHandlerLoopbackTest
{
    private const string NewPassword = "renewed";
    private const string WrongPassword = "wrong";

    private static readonly TimeSpan Timeout = LoginLoopback.Timeout;
    private static readonly TimeSpan Quiet = LoginLoopback.Quiet;

    [Test]
    public void ACallbackAnswersTheFirstLoginInItsCallThenTheDataFlows()
    {
        var reasons = new ConcurrentQueue<string>();
        var testThread = Environment.CurrentManagedThreadId;
        var threads = new ConcurrentQueue<int>();
        using var handler = new LoginHandler((LoginRequest request, string reason) =>
        {
            reasons.Enqueue(reason);
            threads.Enqueue(Environment.CurrentManagedThreadId);
            request.Complete(LoginLoopback.ValidToken());
        });
        using var loopback = new LoginLoopback();

        var client = loopback.ConnectFeed(handler);

        Assert.That(loopback.DataFlows(client), Is.True, "No data after the login");
        Assert.Multiple(() =>
        {
            Assert.That(reasons, Has.Count.EqualTo(1));
            Assert.That(reasons.First(), Does.StartWith("LOGIN"));
            Assert.That(threads.First(), Is.Not.EqualTo(testThread), "The callback ran on the thread of the test");
        });
    }

    [Test]
    public void AnInitialTokenIsSentWithoutACall()
    {
        var calls = 0;
        using var handler = new LoginHandler(
            (LoginRequest request, string _) =>
            {
                Interlocked.Increment(ref calls);
                request.Fail("not expected");
            },
            LoginLoopback.ValidToken());
        using var loopback = new LoginLoopback();

        var client = loopback.ConnectFeed(handler);

        Assert.Multiple(() =>
        {
            Assert.That(loopback.DataFlows(client), Is.True, "No data with the initial token");
            Assert.That(Volatile.Read(ref calls), Is.Zero);
        });
    }

    [Test]
    public void AnotherThreadAnswersTheRequestLater()
    {
        var calls = 0;
        var answered = new ManualResetEventSlim();
        var errors = new ConcurrentQueue<Exception>();
        using var handler = new LoginHandler((LoginRequest request, string _) =>
        {
            Interlocked.Increment(ref calls);
            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(200).ConfigureAwait(false);
                    request.Complete(LoginLoopback.ValidToken());
                    answered.Set();
                }
                catch (Exception e)
                {
                    errors.Enqueue(e);
                }
            });
        });
        using var loopback = new LoginLoopback();

        var client = loopback.ConnectFeed(handler);

        Assert.That(loopback.DataFlows(client), Is.True, "No data after the late answer");
        Assert.Multiple(() =>
        {
            Assert.That(answered.IsSet, Is.True);
            Assert.That(errors.Select(e => e.GetType().Name), Is.Empty);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        });
    }

    [Test]
    public void AProviderReturnsTheTokenFromTheThreadPool()
    {
        var reasons = new ConcurrentQueue<string>();
        var poolThreads = new ConcurrentQueue<bool>();
        using var handler = new LoginHandler((string reason, CancellationToken _) =>
        {
            reasons.Enqueue(reason);
            poolThreads.Enqueue(Thread.CurrentThread.IsThreadPoolThread);
            return Task.FromResult(LoginLoopback.ValidToken());
        });
        using var loopback = new LoginLoopback();

        var client = loopback.ConnectFeed(handler);

        Assert.That(loopback.DataFlows(client), Is.True, "No data after the token of the provider");
        Assert.Multiple(() =>
        {
            Assert.That(reasons, Has.Count.EqualTo(1));
            Assert.That(reasons.First(), Does.StartWith("LOGIN"));
            Assert.That(poolThreads.First(), Is.True, "The provider did not run on the thread pool");
        });
    }

    [Test]
    public void AFaultedProviderFailsTheRequest() =>
        AssertTheProviderFailsTheRequest((_, _) => Task.FromException<AuthToken>(new InvalidOperationException()));

    [Test]
    public void AProviderThatThrowsFailsTheRequest() =>
        AssertTheProviderFailsTheRequest((_, _) => throw new InvalidOperationException());

    [Test]
    public void ACancelledProviderFailsTheRequest() =>
        AssertTheProviderFailsTheRequest((_, _) => Task.FromCanceled<AuthToken>(new CancellationToken(true)));

    [Test]
    public void AProviderThatGivesNoTokenFailsTheRequest() =>
        AssertTheProviderFailsTheRequest((_, _) => Task.FromResult<AuthToken>(null!));

    [Test]
    public void ARejectedTokenCallsTheHandlerWithTheReasonAndAFailStopsTheCalls()
    {
        var reasons = new ConcurrentQueue<string>();
        var calls = 0;
        using var handler = new LoginHandler((LoginRequest request, string reason) =>
        {
            reasons.Enqueue(reason);
            if (Interlocked.Increment(ref calls) == 1)
            {
                request.Complete(LoginLoopback.Token(WrongPassword));
            }
            else
            {
                request.Fail("no valid token in the test");
            }
        });
        using var loopback = new LoginLoopback();

        var client = loopback.ConnectFeed(handler);

        LoginLoopback.WaitUntil(() => reasons.Count >= 2, "the call after the rejected token");
        Assert.Multiple(() =>
        {
            Assert.That(reasons.ElementAt(1), Does.Contain("Access denied"));
            Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data with a rejected token");
            Assert.That(reasons, Has.Count.EqualTo(2), "A call after the failed request");
        });
    }

    [Test]
    public void ATokenSetAfterAFailedRequestIsSentAtTheReconnectWithoutACall()
    {
        var calls = 0;
        using var handler = new LoginHandler((LoginRequest request, string _) =>
        {
            Interlocked.Increment(ref calls);
            request.Fail("no token yet");
        });
        using var loopback = new LoginLoopback();
        var client = loopback.ConnectFeed(handler);
        LoginLoopback.WaitUntil(() => Volatile.Read(ref calls) >= 1, "the first call");
        Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after a failed request");

        handler.SetToken(LoginLoopback.ValidToken());
        client.Endpoint.Reconnect();

        Assert.Multiple(() =>
        {
            Assert.That(loopback.DataFlows(client), Is.True, "No data after the new token and the reconnect");
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        });
    }

    [Test]
    public void ATokenRenewedBeforeTheServerChangesItsPasswordIsSentAtTheNextConnectionWithoutACall()
    {
        var calls = 0;
        using var handler = new LoginHandler((LoginRequest request, string _) =>
        {
            Interlocked.Increment(ref calls);
            request.Complete(LoginLoopback.ValidToken());
        });
        using var loopback = new LoginLoopback();
        var client = loopback.ConnectFeed(handler);
        Assert.That(loopback.DataFlows(client), Is.True, "No data after the first login");

        handler.SetToken(LoginLoopback.Token(NewPassword));

        // The live connection keeps working on the token it logged in with.
        Assert.That(loopback.DataFlows(client), Is.True, "No data on the live connection after the renewal");

        loopback.Restart(NewPassword);

        Assert.Multiple(() =>
        {
            Assert.That(loopback.DataFlows(client), Is.True, "No data after the restart of the server");
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        });
    }

    [Test]
    public void DisposeFailsAPendingRequestAndALaterAnswerDoesNothing()
    {
        var requests = new BlockingCollection<LoginRequest>();
        using var handler = new LoginHandler((LoginRequest request, string _) => requests.Add(request));
        using var loopback = new LoginLoopback();
        var client = loopback.ConnectFeed(handler);
        Assert.That(requests.TryTake(out var request, Timeout), Is.True, "No login request");

        handler.Dispose();

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => request!.Complete(LoginLoopback.ValidToken()));
            Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after an answer to a failed request");
            Assert.That(requests, Is.Empty, "A call after Dispose");
        });
    }

    [Test]
    public void DisposeFromTheCallbackReturnsAndTheHandlerIsNotCalledAgain()
    {
        var calls = 0;
        var returned = new ManualResetEventSlim();
        var errors = new ConcurrentQueue<Exception>();
        LoginHandler? self = null;
        using var handler = new LoginHandler((LoginRequest _, string _) =>
        {
            Interlocked.Increment(ref calls);
            try
            {
                self!.Dispose();
            }
            catch (Exception e)
            {
                errors.Enqueue(e);
            }

            returned.Set();
        });
        self = handler;
        using var loopback = new LoginLoopback();
        var client = loopback.ConnectFeed(handler);

        Assert.That(returned.Wait(Timeout), Is.True, "Dispose from the callback did not return");
        for (var i = 0; i < 3; ++i)
        {
            // Each reconnect has no token to send, so the server asks the released handler for a login.
            client.Endpoint.Reconnect();
            Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after the release of the handler");
        }

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(e => e.GetType().Name), Is.Empty);
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        });
    }

    [Test]
    public void DisposeDoesNotWaitForAProviderInFlightAndItsLaterAnswerDoesNothing()
    {
        var native = new CountingLoginNative();
        var started = new ManualResetEventSlim();
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellation = new ConcurrentQueue<CancellationToken>();
        using var handler = new LoginHandler(
            async (string _, CancellationToken token) =>
            {
                cancellation.Enqueue(token);
                started.Set();
                // A provider that ignores the cancellation and answers after Dispose.
                await release.Task.ConfigureAwait(false);
                return LoginLoopback.ValidToken();
            },
            null,
            native);
        using var loopback = new LoginLoopback();
        try
        {
            var client = loopback.ConnectFeed(handler);
            Assert.That(started.Wait(Timeout), Is.True, "The provider did not start");

            Assert.Multiple(() =>
            {
                Assert.That(Task.Run(handler.Dispose).Wait(Timeout), Is.True, "Dispose waited for the provider");
                Assert.That(cancellation.Single().IsCancellationRequested, Is.True, "The provider was not cancelled");
            });

            release.SetResult(true);
            LoginLoopback.WaitUntil(() => native.Answers >= 1, "the late answer of the provider");
            Assert.Multiple(() =>
            {
                Assert.That(native.Completes, Is.EqualTo(1));
                Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after the late answer");
                Assert.That(cancellation, Has.Count.EqualTo(1), "A call after Dispose");
            });
        }
        finally
        {
            release.TrySetResult(true);
        }
    }

    [Test]
    public void OneHandlerServesTwoEndpointsAndDisposeStopsTheCallsOfBoth()
    {
        var calls = 0;
        using var handler = new LoginHandler((LoginRequest request, string _) =>
        {
            Interlocked.Increment(ref calls);
            request.Complete(LoginLoopback.ValidToken());
        });
        using var loopback = new LoginLoopback();
        var first = loopback.ConnectFeed(handler);
        Assert.That(loopback.DataFlows(first), Is.True, "No data on the first endpoint");

        // The second endpoint connects once the handler has a current token. A connection that starts before the first
        // token and gets the login request of the server after it sends nothing until the server closes it (QDS
        // LoginManager); the README documents it.
        var second = loopback.ConnectFeed(handler);
        Assert.That(loopback.DataFlows(second), Is.True, "No data on the second endpoint");

        handler.Dispose();
        var before = Volatile.Read(ref calls);
        // The new server rejects the token that the connections keep, so both ask the released handler for a login.
        loopback.Restart(NewPassword);

        Assert.Multiple(() =>
        {
            Assert.That(loopback.DataFlows(first, Quiet), Is.False, "Data on the first endpoint after Dispose");
            Assert.That(loopback.DataFlows(second, Quiet), Is.False, "Data on the second endpoint after Dispose");
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(before), "A call after Dispose");
        });
    }

    [Test]
    public void AnExceptionOfTheCallbackFailsTheRequestWithoutItsMessageInAnyLog()
    {
        var marker = NewMarker();
        var native = new CountingLoginNative();
        var log = Capture(() =>
        {
            using var handler = new LoginHandler(
                (LoginRequest _, string _) => throw new InvalidOperationException("token " + marker),
                null,
                native);
            using var loopback = new LoginLoopback();
            var client = loopback.ConnectFeed(handler);

            LoginLoopback.WaitUntil(() => native.Fails >= 1, "the fail of the request");
            Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after the callback threw");
        });

        AssertNoLeak(log, native, typeof(InvalidOperationException), marker);
    }

    [Test]
    public void AnExceptionOfTheProviderFailsTheRequestWithoutItsMessageInAnyLog()
    {
        var marker = NewMarker();
        var native = new CountingLoginNative();
        var log = Capture(() =>
        {
            using var handler = new LoginHandler(
                async (string _, CancellationToken _) =>
                {
                    await Task.Yield();
                    throw new ArgumentException("token " + marker);
                },
                null,
                native);
            using var loopback = new LoginLoopback();
            var client = loopback.ConnectFeed(handler);

            LoginLoopback.WaitUntil(() => native.Fails >= 1, "the fail of the request");
            Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after the provider threw");
        });

        AssertNoLeak(log, native, typeof(ArgumentException), marker);
    }

    [Test]
    public void TheTokensOfAHandlerReachNoLog()
    {
        var marker = NewMarker();
        var native = new CountingLoginNative();
        var bearer = AuthToken.CreateBearerToken("bearer-" + marker);
        var replaced = LoginLoopback.Token("replaced-" + marker);
        var rejected = LoginLoopback.Token("rejected-" + marker);
        var calls = 0;
        var log = Capture(() =>
        {
            using var handler = new LoginHandler(
                (LoginRequest _, string _) =>
                {
                    Interlocked.Increment(ref calls);
                    throw new InvalidOperationException(
                        "rejected " + rejected.HttpAuthorization + " of " + replaced.HttpAuthorization + " " + marker);
                },
                bearer,
                native);
            handler.SetToken(replaced);
            handler.SetToken(rejected);
            using var loopback = new LoginLoopback();
            var client = loopback.ConnectFeed(handler);

            // The server rejects the current token, so the handler is called and throws.
            LoginLoopback.WaitUntil(() => native.Fails >= 1, "the fail of the request");
            Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data with a rejected token");
        });

        Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        AssertNoLeak(
            log,
            native,
            typeof(InvalidOperationException),
            marker,
            bearer.HttpAuthorization,
            replaced.HttpAuthorization,
            rejected.HttpAuthorization);
    }

    [Test]
    public void UserAndPasswordOfTheEndpointStillLogIn()
    {
        using var loopback = new LoginLoopback();

        var client = loopback.Connect(
            Create(Role.Feed).User(LoginLoopback.User).Password(LoginLoopback.Password),
            loopback.Address);

        Assert.That(loopback.DataFlows(client), Is.True, "No data with the user and the password of the endpoint");
    }

    private static void AssertTheProviderFailsTheRequest(Func<string, CancellationToken, Task<AuthToken>> provider)
    {
        var native = new CountingLoginNative();
        using var handler = new LoginHandler(provider, null, native);
        using var loopback = new LoginLoopback();

        var client = loopback.ConnectFeed(handler);

        LoginLoopback.WaitUntil(() => native.Fails >= 1, "the fail of the request");
        Assert.That(loopback.DataFlows(client, Quiet), Is.False, "Data after the provider failed");
        Assert.Multiple(() =>
        {
            Assert.That(native.Fails, Is.EqualTo(1));
            Assert.That(native.Completes, Is.Zero);
        });
    }

    private static string NewMarker() =>
        "MARKER" + Guid.NewGuid().ToString("N");

    /// <summary>
    /// Runs the action with <see cref="Console.Error"/> redirected to a buffer and returns what was written there.
    /// </summary>
    private static string Capture(Action action)
    {
        var buffer = new StringWriter();
        var original = Console.Error;
        Console.SetError(TextWriter.Synchronized(buffer));
        try
        {
            action();
        }
        finally
        {
            Console.SetError(original);
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Checks that the exception was reported by its type and that no secret reached <see cref="Console.Error"/> or a
    /// failure message sent to the native library. The messages of the assertions never carry the secrets.
    /// </summary>
    // The constraints on strings would print the log and the secrets in their messages, so the checks are boolean.
#pragma warning disable NUnit2011
    private static void AssertNoLeak(string log, CountingLoginNative native, Type exception, params string[] secrets)
    {
        var failMessages = native.FailMessages.ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                log.Contains(exception.FullName!),
                Is.True,
                "The exception was not reported to Console.Error by its type");
            Assert.That(
                failMessages.Any(m => m != null && m.Contains(exception.FullName!)),
                Is.True,
                "The failure message does not name the type of the exception");
            for (var i = 0; i < secrets.Length; ++i)
            {
                var secret = secrets[i];
                Assert.That(log.Contains(secret), Is.False, $"Secret #{i} reached Console.Error");
                Assert.That(
                    failMessages.Any(m => m != null && m.Contains(secret)),
                    Is.False,
                    $"Secret #{i} reached a failure message of the native library");
            }
        });
    }
#pragma warning restore NUnit2011
}
