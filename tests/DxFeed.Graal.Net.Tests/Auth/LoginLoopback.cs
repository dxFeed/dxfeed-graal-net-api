// <copyright file="LoginLoopback.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Auth;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// A publisher on a free loopback port that requires the basic login of a user (the built-in realm of QDS,
/// <c>auth=user:password</c>), and the feed endpoints that connect to it through a login handler.
/// Each feed connection gets a login request of the server.
/// </summary>
internal sealed class LoginLoopback : IDisposable
{
    public const string User = "user";
    public const string Password = "secret";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly DXEndpoint _publisher;
    private readonly List<DXEndpoint> _feeds = new();

    public LoginLoopback()
    {
        Port = TestNetwork.GetFreePort();
        _publisher = Create(Role.Publisher).Connect($":{Port}[bindAddr=127.0.0.1,auth={User}:{Password}]");
        var stopwatch = Stopwatch.StartNew();
        while (!_publisher.GetConnectors().Any(c => c.State == MessageConnectorState.Connected))
        {
            Assert.That(stopwatch.Elapsed, Is.LessThan(Timeout), "The publisher did not bind its port");
            Thread.Sleep(20);
        }
    }

    public int Port { get; }

    /// <summary>
    /// Creates a token that the publisher accepts.
    /// </summary>
    /// <returns>The token.</returns>
    public static AuthToken ValidToken() =>
        AuthToken.CreateBasicToken(User, Password);

    /// <summary>
    /// Connects a new feed endpoint to the publisher through the handler; the endpoint is closed with the loopback.
    /// </summary>
    /// <param name="handler">The login handler.</param>
    /// <returns>The feed endpoint.</returns>
    public DXEndpoint ConnectFeed(LoginHandler handler)
    {
        var feed = Create(Role.Feed);
        _feeds.Add(feed);
        return feed.Connect(handler.Address($"127.0.0.1:{Port}[reconnectDelay=100]"));
    }

    public void Dispose()
    {
        foreach (var feed in _feeds)
        {
            feed.Close();
        }

        _publisher.Close();
    }
}
