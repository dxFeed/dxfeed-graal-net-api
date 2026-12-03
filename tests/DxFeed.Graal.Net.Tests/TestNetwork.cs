// <copyright file="TestNetwork.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Net;
using System.Net.Sockets;

namespace DxFeed.Graal.Net.Tests;

/// <summary>
/// Network helpers of the tests.
/// </summary>
internal static class TestNetwork
{
    /// <summary>
    /// Gets a loopback TCP port that is free now.
    /// </summary>
    /// <returns>The port.</returns>
    public static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
