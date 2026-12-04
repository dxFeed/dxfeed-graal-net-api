// <copyright file="OnDemandTesting.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// Helpers of the on-demand service tests. The address <see cref="Address"/> enables the replay mode without an
/// on-demand server: nothing listens on its port, so no data comes.
/// </summary>
internal static class OnDemandTesting
{
    public const string Address = "(ondemand:127.0.0.1:1)";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Connects the endpoint to <see cref="Address"/> and waits until its service supports the replay.
    /// </summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <returns>The service of the endpoint.</returns>
    public static OnDemandService ConnectedService(DXEndpoint endpoint)
    {
        var service = OnDemandService.GetInstance(endpoint);
        endpoint.Connect(Address);
        var stopwatch = Stopwatch.StartNew();
        while (!service.IsReplaySupported)
        {
            Assert.That(stopwatch.Elapsed, Is.LessThan(Timeout), "The replay did not become supported");
            Thread.Sleep(20);
        }

        return service;
    }
}
