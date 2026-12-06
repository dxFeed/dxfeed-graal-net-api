// <copyright file="DiagnoseProbe.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// The outcome of a TCP connect to one IP address.
/// </summary>
/// <param name="Ip">The IP address.</param>
/// <param name="Connected">Whether the connect succeeded.</param>
/// <param name="Millis">The time of the connect or of its failure, in milliseconds.</param>
/// <param name="Error">The reason of the failure (a socket error code or an exception type); <c>null</c> on success.
/// </param>
public sealed record DiagnoseIpProbe(string Ip, bool Connected, long Millis, string? Error);

/// <summary>
/// The outcome of the probe of a host: the DNS lookup and a TCP connect to each of its IP addresses.
/// </summary>
/// <param name="Resolved">Whether the host resolved.</param>
/// <param name="Error">The reason why the host did not resolve; <c>null</c> when it did.</param>
/// <param name="Ips">The IP addresses with the outcome of the connect to each.</param>
public sealed record DiagnoseHostProbe(bool Resolved, string? Error, IReadOnlyList<DiagnoseIpProbe> Ips);

/// <summary>
/// The network probe of the Diagnose tool. Its errors are named by a socket error code or an exception type, never by
/// the message of an exception.
/// </summary>
public static class DiagnoseProbe
{
    /// <summary>
    /// Resolves a host and tries a TCP connect to each of its IP addresses.
    /// </summary>
    /// <param name="host">The host name or IP address.</param>
    /// <param name="port">The port.</param>
    /// <param name="timeout">The time of the DNS lookup and of each connect.</param>
    /// <returns>The outcome.</returns>
    public static DiagnoseHostProbe Probe(string host, int port, TimeSpan timeout)
    {
        IPAddress[] addresses;
        try
        {
            var lookup = Dns.GetHostAddressesAsync(host);
            if (!lookup.Wait(timeout))
            {
                Observe(lookup);
                return new(false, "timed out", Array.Empty<DiagnoseIpProbe>());
            }

            addresses = lookup.Result;
        }
        catch (Exception e)
        {
            return new(false, ErrorName(e), Array.Empty<DiagnoseIpProbe>());
        }

        if (addresses.Length == 0)
        {
            return new(false, "no IP address", Array.Empty<DiagnoseIpProbe>());
        }

        var ips = new List<DiagnoseIpProbe>();
        foreach (var address in addresses)
        {
            ips.Add(Connect(address, port, timeout));
        }

        return new(true, null, ips);
    }

    /// <summary>
    /// Names an error of the probe without the message of the exception: the socket error code of a socket exception,
    /// otherwise the type of the exception.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The name.</returns>
    public static string ErrorName(Exception exception)
    {
        while (exception is AggregateException { InnerException: { } inner })
        {
            exception = inner;
        }

        return exception is SocketException socket
            ? socket.SocketErrorCode.ToString()
            : exception.GetType().Name;
    }

    private static DiagnoseIpProbe Connect(IPAddress address, int port, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        Socket? socket = null;
        try
        {
            // The constructor throws too where the address family is not supported (IPv6 turned off).
            socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            var connect = socket.ConnectAsync(new IPEndPoint(address, port));
            if (!connect.Wait(timeout))
            {
                Observe(connect);
                return new(address.ToString(), false, watch.ElapsedMilliseconds, "timed out");
            }

            return new(address.ToString(), true, watch.ElapsedMilliseconds, null);
        }
        catch (Exception e)
        {
            return new(address.ToString(), false, watch.ElapsedMilliseconds, ErrorName(e));
        }
        finally
        {
            socket?.Dispose();
        }
    }

    // A task that is left behind must not end as an unobserved exception.
    private static void Observe(Task task) =>
        task.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
}
