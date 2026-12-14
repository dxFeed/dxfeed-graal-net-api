// <copyright file="TestNetwork.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace DxFeed.Graal.Net.Tests;

/// <summary>
/// Network helpers of the tests.
/// </summary>
internal static class TestNetwork
{
    // The ports come from below the ephemeral ranges (32768-60999 on Linux, 49152-65535 on Windows and macOS). A port
    // that the system gives to port 0 is an ephemeral one: once it is released, any outgoing connection of this or
    // another process (the test frameworks run in parallel) can take it before the endpoint binds it. The SDK does
    // not report the port it bound for port 0, so the tests still choose the port themselves.
    private const int FirstPort = 20000;
    private const int PortCount = 12000;

    private static readonly object Lock = new();
    private static readonly HashSet<int> Given = new();
    private static readonly Random Random = NewRandom();

    /// <summary>
    /// Gets a TCP port that no socket uses now and that no other call of this process got: a random port below the
    /// ephemeral range that can be bound on the loopback and on all addresses.
    /// </summary>
    /// <returns>The port.</returns>
    public static int GetFreePort()
    {
        lock (Lock)
        {
            for (var attempt = 0; attempt < PortCount; ++attempt)
            {
                var port = FirstPort + Random.Next(PortCount);
                if (!Given.Contains(port) && CanBind(IPAddress.Loopback, port) && CanBind(IPAddress.Any, port))
                {
                    Given.Add(port);
                    return port;
                }
            }
        }

        throw new InvalidOperationException("No free TCP port");
    }

    /// <summary>
    /// Creates the generator of the ports, with a seed of its own. On .NET Framework, <c>new Random()</c> takes its
    /// seed from <see cref="Environment.TickCount"/>, and the test hosts of all target frameworks run in parallel: two
    /// hosts that create the generator in the same tick choose the same ports in the same order, and one of them binds
    /// a port that the other has just found free. A port of one process is invisible to <see cref="Given"/> of another,
    /// so only independent choices keep the processes apart.
    /// </summary>
    /// <returns>The generator.</returns>
    internal static Random NewRandom()
    {
        var seed = new byte[sizeof(int)];
        using (var generator = RandomNumberGenerator.Create())
        {
            generator.GetBytes(seed);
        }

        return new Random(BitConverter.ToInt32(seed, 0));
    }

    private static bool CanBind(IPAddress address, int port)
    {
        var listener = new TcpListener(address, port);
        try
        {
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        finally
        {
            listener.Stop();
        }
    }
}
