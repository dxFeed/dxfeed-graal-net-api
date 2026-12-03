// <copyright file="MetricsServerTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the <c>/metrics</c> server over real sockets on the loopback.
/// </summary>
[TestFixture]
public class MetricsServerTest
{
    private static NetTestMetricsServer Start(string host = "127.0.0.1", int port = 0, Action<string>? onScrape = null)
    {
        Assert.That(NetTestMetricsServer.TryStart("t", host, port, onScrape, out var server, out var error), Is.True, error);
        return server!;
    }

    private static string Exchange(NetTestMetricsServer server, string request, bool ipv6 = false)
    {
        using var client = new TcpClient(ipv6 ? AddressFamily.InterNetworkV6 : AddressFamily.InterNetwork);
        client.ReceiveTimeout = 10_000;
        client.Connect(ipv6 ? IPAddress.IPv6Loopback : IPAddress.Loopback, server.Port);
        var bytes = Encoding.ASCII.GetBytes(request);
        client.GetStream().Write(bytes, 0, bytes.Length);
        return ReadAll(client);
    }

    private static string ReadAll(TcpClient client)
    {
        var sb = new StringBuilder();
        var buffer = new byte[4096];
        var stream = client.GetStream();
        try
        {
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                sb.Append(Encoding.UTF8.GetString(buffer, 0, read));
            }
        }
        catch (IOException)
        {
            // A dropped client may see a reset instead of the end of the stream.
        }

        return sb.ToString();
    }

    [Test]
    public void GetReturnsTheCachedTextWithTheContentType()
    {
        using var server = Start();
        server.Update("nettest_info{a=\"b\"} 1\n");
        var response = Exchange(server, "GET /metrics HTTP/1.1\r\nHost: x\r\n\r\n");
        Assert.Multiple(() =>
        {
            Assert.That(response, Does.StartWith("HTTP/1.0 200 OK\r\n"));
            Assert.That(response, Does.Contain("Content-Type: text/plain; version=0.0.4; charset=utf-8\r\n"));
            Assert.That(response, Does.Contain("Content-Length: 22\r\n"));
            Assert.That(response, Does.Contain("Connection: close\r\n"));
            Assert.That(response, Does.EndWith("\r\n\r\nnettest_info{a=\"b\"} 1\n"));
        });
    }

    [Test]
    public void BeforeTheFirstUpdateTheExpositionIsEmpty()
    {
        using var server = Start();
        var response = Exchange(server, "GET /metrics HTTP/1.0\r\n\r\n");
        Assert.That(response, Does.StartWith("HTTP/1.0 200 OK\r\n").And.EndWith("Content-Length: 0\r\nConnection: close\r\n\r\n"));
    }

    [Test]
    public void HeadReturnsTheHeadersOnly()
    {
        using var server = Start();
        server.Update("abc\n");
        var response = Exchange(server, "HEAD /metrics HTTP/1.1\r\n\r\n");
        Assert.Multiple(() =>
        {
            Assert.That(response, Does.StartWith("HTTP/1.0 200 OK\r\n"));
            Assert.That(response, Does.Contain("Content-Length: 4\r\n"));
            Assert.That(response, Does.EndWith("\r\n\r\n"));
        });
    }

    [Test]
    public void QueryStringIsIgnored()
    {
        using var server = Start();
        Assert.That(Exchange(server, "GET /metrics?x=1 HTTP/1.1\r\n\r\n"), Does.StartWith("HTTP/1.0 200 OK"));
    }

    [Test]
    public void HeadEndedByBareLineFeedsIsServed()
    {
        using var server = Start();
        Assert.That(Exchange(server, "GET /metrics HTTP/1.0\nHost: x\n\n"), Does.StartWith("HTTP/1.0 200 OK"));
    }

    [Test]
    public void OtherMethodsGet405WithAllow()
    {
        using var server = Start();
        var response = Exchange(server, "POST /metrics HTTP/1.1\r\nContent-Length: 0\r\n\r\n");
        Assert.Multiple(() =>
        {
            Assert.That(response, Does.StartWith("HTTP/1.0 405 Method Not Allowed\r\n"));
            Assert.That(response, Does.Contain("Allow: GET, HEAD\r\n"));
        });
    }

    [Test]
    public void OtherPathsGet404()
    {
        using var server = Start();
        Assert.That(Exchange(server, "GET /other HTTP/1.1\r\n\r\n"), Does.StartWith("HTTP/1.0 404 Not Found\r\n"));
    }

    [Test]
    public void OversizedHeadIsDroppedAndTheNextClientIsServed()
    {
        using var server = Start();
        server.Update("ok\n");
        var big = "GET /metrics HTTP/1.1\r\nX: " + new string('a', 9000);
        var dropped = Exchange(server, big);
        var served = Exchange(server, "GET /metrics HTTP/1.1\r\n\r\n");
        Assert.Multiple(() =>
        {
            Assert.That(dropped, Is.Empty, "no answer to an oversized head");
            Assert.That(served, Does.EndWith("\r\n\r\nok\n"));
        });
    }

    [Test]
    public void SilentClientIsDroppedAfterTheTimeoutAndTheNextClientIsServed()
    {
        using var server = Start();
        server.Update("ok\n");
        using var silent = new TcpClient();
        silent.Connect(IPAddress.Loopback, server.Port);
        var watch = Stopwatch.StartNew();
        using var next = new TcpClient();
        next.ReceiveTimeout = 10_000;
        next.Connect(IPAddress.Loopback, server.Port);
        var request = Encoding.ASCII.GetBytes("GET /metrics HTTP/1.1\r\n\r\n");
        next.GetStream().Write(request, 0, request.Length);
        var response = ReadAll(next);
        Assert.Multiple(() =>
        {
            Assert.That(response, Does.EndWith("\r\n\r\nok\n"));
            Assert.That(watch.Elapsed, Is.GreaterThan(TimeSpan.FromSeconds(1.5)), "the silent client held the server for the timeout");
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(8)));
        });
    }

    [Test]
    public void ScrapesServeTheCachedTextOnly()
    {
        var served = new List<string>();
        using var server = Start(onScrape: served.Add);
        server.Update("one\n");
        Exchange(server, "GET /metrics HTTP/1.1\r\n\r\n");
        server.Update("two\n");
        Exchange(server, "GET /metrics HTTP/1.1\r\n\r\n");
        Exchange(server, "GET /other HTTP/1.1\r\n\r\n");
        Assert.Multiple(() =>
        {
            Assert.That(server.Scrapes, Is.EqualTo(2));
            Assert.That(served, Is.EqualTo(new[] { "one\n", "two\n" }));
        });
    }

    [Test]
    public void PortZeroGivesTheRealPort()
    {
        using var server = Start();
        Assert.Multiple(() =>
        {
            Assert.That(server.Port, Is.GreaterThan(0));
            Assert.That(server.Host, Is.EqualTo("127.0.0.1"));
        });
    }

    [Test]
    public void Ipv6LoopbackBindsAndTheHostIsBracketed()
    {
        if (!Socket.OSSupportsIPv6)
        {
            Assert.Ignore("IPv6 is not available");
        }

        if (!NetTestMetricsServer.TryStart("t", "[::1]", 0, out var server, out var error))
        {
            Assert.Ignore("IPv6 loopback is not available: " + error);
        }

        using (server)
        {
            server!.Update("v6\n");
            Assert.Multiple(() =>
            {
                Assert.That(server.Host, Is.EqualTo("[::1]"));
                Assert.That(server.Port, Is.GreaterThan(0));
                Assert.That(Exchange(server, "GET /metrics HTTP/1.1\r\n\r\n", ipv6: true), Does.EndWith("\r\n\r\nv6\n"));
            });
        }
    }

    [Test]
    public void OccupiedPortFailsAtTheBindWithAReason()
    {
        using var first = Start();
        var ok = NetTestMetricsServer.TryStart("t", "127.0.0.1", first.Port, out var second, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(second, Is.Null);
            Assert.That(error, Does.Contain("cannot bind the metrics port 127.0.0.1:" + first.Port));
        });
    }

    [Test]
    public void UnresolvableHostFailsWithAReason()
    {
        var ok = NetTestMetricsServer.TryStart("t", "no-such-host.invalid", 0, out var server, out var error);
        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(server, Is.Null);
            Assert.That(error, Does.Contain("cannot resolve the metrics host 'no-such-host.invalid'"));
        });
    }

    [Test]
    public void DisposeStopsTheThreadAndTheListener()
    {
        var server = Start();
        var port = server.Port;
        server.Dispose();
        server.Dispose();
        using var client = new TcpClient();
        Assert.Throws<SocketException>(() => client.Connect(IPAddress.Loopback, port));
    }
}

#endif
