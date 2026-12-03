// <copyright file="NetTestMetricsServer.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The <c>/metrics</c> server of NetTest: HTTP/1.0 over a raw <see cref="TcpListener"/>, one client at a time. It serves
/// a cached text that the statistics thread swaps in with <see cref="Update"/>, so a scrape never touches the native
/// library: the thread of the server does not call it, and the text is the only thing it reads.
/// </summary>
public sealed class NetTestMetricsServer : IDisposable
{
    /// <summary>
    /// The largest request head in bytes; a client that sends more is dropped.
    /// </summary>
    public const int MaxHeadBytes = 8192;

    /// <summary>
    /// The time a client may stay silent; after it the client is dropped.
    /// </summary>
    public static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(5);

    private readonly TcpListener _listener;
    private readonly Thread _thread;
    private string _text = string.Empty;
    private long _scrapes;
    private int _disposed;

    private NetTestMetricsServer(string name, TcpListener listener, string host, int port)
    {
        _listener = listener;
        Host = host;
        Port = port;
        _thread = new Thread(Serve) { Name = name + " metrics", IsBackground = true };
    }

    /// <summary>
    /// Gets the host text for the metrics line: the host as given, an IPv6 address in brackets.
    /// </summary>
    public string Host { get; }

    /// <summary>
    /// Gets the bound port: the real one when 0 was asked for.
    /// </summary>
    public int Port { get; }

    /// <summary>
    /// Gets the requests answered from the cached text, the test seam of the rule that a scrape reads that text and
    /// nothing else.
    /// </summary>
    public long Scrapes =>
        Interlocked.Read(ref _scrapes);

    /// <summary>
    /// Gets the hook called on the thread of the server after each scrape of <c>/metrics</c>, with the text served.
    /// A test uses it to prove that the server reads the cache only.
    /// </summary>
    public Action<string>? OnScrape { get; init; }

    /// <summary>
    /// Binds the port and starts the server. Call it before the first endpoint, so that a port in use or an unknown host
    /// ends the run at once.
    /// </summary>
    /// <param name="name">The name of the run: the thread is called <c>name metrics</c>.</param>
    /// <param name="host">The host: an IP address (IPv6 in brackets or not), or a name to resolve.</param>
    /// <param name="port">The port; 0 takes a free one.</param>
    /// <param name="server">The server when it started.</param>
    /// <param name="error">The reason when it did not.</param>
    /// <returns>True when the port is bound and the server runs.</returns>
    public static bool TryStart(string name, string host, int port, out NetTestMetricsServer? server, out string? error) =>
        TryStart(name, host, port, null, out server, out error);

    /// <summary>
    /// Binds the port and starts the server, with the hook <see cref="OnScrape"/>.
    /// </summary>
    /// <param name="name">The name of the run.</param>
    /// <param name="host">The host.</param>
    /// <param name="port">The port; 0 takes a free one.</param>
    /// <param name="onScrape">The hook of <see cref="OnScrape"/>, or null.</param>
    /// <param name="server">The server when it started.</param>
    /// <param name="error">The reason when it did not.</param>
    /// <returns>True when the port is bound and the server runs.</returns>
    public static bool TryStart(
        string name,
        string host,
        int port,
        Action<string>? onScrape,
        out NetTestMetricsServer? server,
        out string? error)
    {
        server = null;
        var bare = host.Length > 1 && host[0] == '[' && host[^1] == ']' ? host.Substring(1, host.Length - 2) : host;
        IPAddress? address;
        if (!IPAddress.TryParse(bare, out address))
        {
            try
            {
                var addresses = Dns.GetHostAddresses(bare);
                address = addresses.Length > 0 ? addresses[0] : null;
            }
            catch (Exception e) when (e is SocketException or ArgumentException)
            {
                address = null;
            }

            if (address == null)
            {
                error = $"cannot resolve the metrics host '{host}'";
                return false;
            }
        }

        var listener = new TcpListener(address, port);
        try
        {
            listener.Start();
        }
        catch (SocketException e)
        {
            listener.Stop();
            error = $"cannot bind the metrics port {host}:{port.ToString(CultureInfo.InvariantCulture)}: {e.Message}";
            return false;
        }

        var bound = ((IPEndPoint)listener.LocalEndpoint).Port;
        var text = address.AddressFamily == AddressFamily.InterNetworkV6 && IPAddress.TryParse(bare, out _) ? "[" + bare + "]" : bare;
        server = new NetTestMetricsServer(name, listener, text, bound) { OnScrape = onScrape };
        server._thread.Start();
        error = null;
        return true;
    }

    /// <summary>
    /// Swaps in the text the next scrapes serve.
    /// </summary>
    /// <param name="text">The exposition.</param>
    public void Update(string text) =>
        Volatile.Write(ref _text, text);

    /// <summary>
    /// Stops the listener and waits for the thread, for a bounded time.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _listener.Stop();
        if (_thread.IsAlive && Thread.CurrentThread != _thread)
        {
            _thread.Join(JoinTimeout);
        }
    }

    private static string Reason(int status) =>
        status switch
        {
            200 => "OK",
            404 => "Not Found",
            405 => "Method Not Allowed",
            _ => "Bad Request",
        };

    /// <summary>
    /// Reads the request head up to the empty line; null when the client is silent, too long or gone.
    /// </summary>
    private static string? ReadHead(NetworkStream stream)
    {
        var buffer = new byte[MaxHeadBytes];
        var length = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (length < MaxHeadBytes && watch.Elapsed < ReceiveTimeout)
        {
            int read;
            try
            {
                read = stream.Read(buffer, length, MaxHeadBytes - length);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                return null;
            }

            if (read <= 0)
            {
                return null;
            }

            length += read;
            var head = Encoding.Latin1.GetString(buffer, 0, length);
            if (head.Contains("\r\n\r\n", StringComparison.Ordinal) || head.Contains("\n\n", StringComparison.Ordinal))
            {
                return head;
            }
        }

        return null;
    }

    private void Serve()
    {
        while (Volatile.Read(ref _disposed) == 0)
        {
            TcpClient client;
            try
            {
                client = _listener.AcceptTcpClient();
            }
            catch (SocketException e) when (IsDroppedClient(e) && Volatile.Read(ref _disposed) == 0)
            {
                // A client that went away before it was accepted: the server goes on.
                continue;
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            using (client)
            {
                try
                {
                    Handle(client);
                }
                catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException
                                              or InvalidOperationException)
                {
                    // The client went away (GetStream of a closed socket throws InvalidOperationException): the next
                    // one is served.
                }
            }
        }
    }

    private static bool IsDroppedClient(SocketException e) =>
        e.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionAborted;

    private void Handle(TcpClient client)
    {
        client.ReceiveTimeout = (int)ReceiveTimeout.TotalMilliseconds;
        client.SendTimeout = (int)ReceiveTimeout.TotalMilliseconds;
        var stream = client.GetStream();
        var head = ReadHead(stream);
        if (head == null)
        {
            return;
        }

        var lineEnd = head.IndexOf('\n', StringComparison.Ordinal);
        var parts = head.Substring(0, lineEnd < 0 ? head.Length : lineEnd).TrimEnd('\r').Split(' ');
        var method = parts[0];
        var target = parts.Length > 1 ? parts[1] : string.Empty;
        var query = target.IndexOf('?', StringComparison.Ordinal);
        var path = query < 0 ? target : target.Substring(0, query);

        if (path != "/metrics")
        {
            Write(stream, 404, "text/plain; charset=utf-8", "not found\n", true, null);
        }
        else if (method is "GET" or "HEAD")
        {
            var text = Volatile.Read(ref _text);
            Write(stream, 200, NetTestExposition.ContentType, text, method == "GET", null);
            Interlocked.Increment(ref _scrapes);
            OnScrape?.Invoke(text);
        }
        else
        {
            Write(stream, 405, "text/plain; charset=utf-8", "method not allowed\n", true, "Allow: GET, HEAD\r\n");
        }
    }

    private static void Write(NetworkStream stream, int status, string contentType, string body, bool withBody, string? extra)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        var header = string.Create(
            CultureInfo.InvariantCulture,
            $"HTTP/1.0 {status} {Reason(status)}\r\nContent-Type: {contentType}\r\nContent-Length: {bytes.Length}\r\n{extra}Connection: close\r\n\r\n");
        var head = Encoding.ASCII.GetBytes(header);
        stream.Write(head, 0, head.Length);
        if (withBody)
        {
            stream.Write(bytes, 0, bytes.Length);
        }

        stream.Flush();
    }
}
