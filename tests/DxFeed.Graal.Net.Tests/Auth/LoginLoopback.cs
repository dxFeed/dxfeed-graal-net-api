// <copyright file="LoginLoopback.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// A publisher on a free loopback port that requires the basic login of a user (the built-in realm of QDS,
/// <c>auth=user:password</c>), and the feed endpoints that connect to it, each subscribed to the quotes of one symbol.
/// Each feed connection gets a login request of the server.
/// </summary>
/// <remarks>
/// The basic realm keeps one session per token and closes it with the first connection that used it, so the server
/// closes every later connection with that token at once. A test that needs the client to connect again with a token
/// the server already accepted restarts the server (<see cref="Restart"/>) rather than reconnecting the client.
/// </remarks>
internal sealed class LoginLoopback : IDisposable
{
    public const string User = "user";
    public const string Password = "secret";
    public const string Symbol = "LOGIN-TEST";

    /// <summary>
    /// The bound of every wait for something that must happen; generous for slow CI machines.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// The time during which something that must not happen is watched for.
    /// </summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromSeconds(1);

    private readonly List<LoginClient> _clients = new();
    private DXEndpoint _publisher;
    private double _price;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginLoopback"/> class: starts a publisher that requires the
    /// password.
    /// </summary>
    /// <param name="password">The password of the user.</param>
    public LoginLoopback(string password = Password)
    {
        Port = TestNetwork.GetFreePort();
        _publisher = Start(Port, password);
    }

    public int Port { get; }

    /// <summary>
    /// Gets the address of the publisher without options.
    /// </summary>
    public string PlainAddress =>
        $"127.0.0.1:{Port}";

    /// <summary>
    /// Gets the address of the publisher with a short reconnect delay, to which a handler adds its login property.
    /// </summary>
    public string Address =>
        $"{PlainAddress}[reconnectDelay=100]";

    /// <summary>
    /// Creates a token that the publisher accepts.
    /// </summary>
    /// <returns>The token.</returns>
    public static AuthToken ValidToken() =>
        AuthToken.CreateBasicToken(User, Password);

    /// <summary>
    /// Creates a basic token of the user with the password.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <returns>The token.</returns>
    public static AuthToken Token(string password) =>
        AuthToken.CreateBasicToken(User, password);

    /// <summary>
    /// Waits until the condition holds; fails the test after <see cref="Timeout"/>.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="what">What the test waits for, for the message of the failure; never a token.</param>
    public static void WaitUntil(Func<bool> condition, string what)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.That(stopwatch.Elapsed, Is.LessThan(Timeout), $"Timed out waiting for {what}");
            Thread.Sleep(20);
        }
    }

    /// <summary>
    /// Connects a new feed endpoint to the publisher through the handler; the endpoint is closed with the loopback.
    /// </summary>
    /// <param name="handler">The login handler.</param>
    /// <returns>The client.</returns>
    public LoginClient ConnectFeed(LoginHandler handler) =>
        Connect(Create(Role.Feed), handler.Address(Address));

    /// <summary>
    /// Connects the feed endpoint to the address; the endpoint is closed with the loopback.
    /// </summary>
    /// <param name="feed">The feed endpoint, not connected yet.</param>
    /// <param name="address">The address.</param>
    /// <returns>The client.</returns>
    public LoginClient Connect(DXEndpoint feed, string address)
    {
        var client = new LoginClient(feed);
        _clients.Add(client);
        feed.Connect(address);
        return client;
    }

    /// <summary>
    /// Publishes quotes until the client receives one, within the time.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="time">The time; <see cref="Timeout"/> by default.</param>
    /// <returns><c>true</c> if the client received a quote.</returns>
    public bool DataFlows(LoginClient client, TimeSpan? time = null)
    {
        var before = client.Events;
        var limit = time ?? Timeout;
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < limit)
        {
            _price += 1;
            _publisher.GetPublisher().PublishEvents(new Quote(Symbol) { BidPrice = _price });
            if (client.Events > before)
            {
                return true;
            }

            Thread.Sleep(20);
        }

        return client.Events > before;
    }

    /// <summary>
    /// Replaces the publisher with a new one on the same port that requires the password, so the clients connect
    /// again.
    /// </summary>
    /// <param name="password">The password of the user.</param>
    public void Restart(string password)
    {
        // The port is free for the new publisher once the old one has terminated.
        _publisher.CloseAndAwaitTermination();
        _publisher = Start(Port, password);
    }

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        _publisher.Close();
    }

    private static DXEndpoint Start(int port, string password)
    {
        var publisher = Create(Role.Publisher).Connect($":{port}[bindAddr=127.0.0.1,auth={User}:{password}]");
        var stopwatch = Stopwatch.StartNew();
        while (!publisher.GetConnectors().Any(c => c.State == MessageConnectorState.Connected))
        {
            if (stopwatch.Elapsed >= Timeout)
            {
                publisher.Close();
                Assert.Fail("The publisher did not bind its port");
            }

            Thread.Sleep(20);
        }

        return publisher;
    }
}

/// <summary>
/// A feed endpoint subscribed to the quotes of <see cref="LoginLoopback.Symbol"/>, counting them.
/// </summary>
internal sealed class LoginClient : IDisposable
{
    private readonly DXFeedSubscription _subscription;
    private int _events;

    public LoginClient(DXEndpoint endpoint)
    {
        Endpoint = endpoint;
        _subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        _subscription.AddEventListener(events => Interlocked.Add(ref _events, events.Count()));
        _subscription.AddSymbols(LoginLoopback.Symbol);
    }

    public DXEndpoint Endpoint { get; }

    public int Events =>
        Volatile.Read(ref _events);

    public void Dispose()
    {
        Endpoint.Close();
        _subscription.Close();
    }
}
