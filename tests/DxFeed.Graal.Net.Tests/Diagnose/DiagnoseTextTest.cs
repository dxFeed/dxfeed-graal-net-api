// <copyright file="DiagnoseTextTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER // The Tools target net10.0: only the test builds that reference them test them.

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Tools.Diagnose;

namespace DxFeed.Graal.Net.Tests.Diagnose;

/// <summary>
/// The parts of the Diagnose tool that need no network: the masking of the credentials, the hosts and ports of an
/// address and the verdict. The vectors are those of the Diagnose tool of the C++ API.
/// </summary>
[TestFixture]
public class DiagnoseTextTest
{
    [TestCase("host:7300[login=abc,password=s3cr3t]", "host:7300[login=***,password=***]")]
    [TestCase("host:7300[user=me,Password=s3cr3t,tls=true]", "host:7300[user=***,Password=***,tls=true]")]
    [TestCase("dxfeed.password=s3cr3t,dxfeed.address=host:7300", "dxfeed.password=***,dxfeed.address=host:7300")]
    [TestCase("-Ddxfeed.user=me -Ddxfeed.password=s3cr3t", "-Ddxfeed.user=*** -Ddxfeed.password=***")]
    [TestCase("tls+me:s3cr3t@host:7300", "tls+***@host:7300")]
    [TestCase("connect to me:s3cr3t@host:7300 failed", "connect to ***@host:7300 failed")]
    [TestCase("token=abc def", "token=*** def")]
    [TestCase("Quote{AAPL, bid=1.5@Q}", "Quote{AAPL, bid=1.5@Q}")]
    [TestCase("no secrets: host:7300", "no secrets: host:7300")]
    [TestCase("ssl[trustStore=a.jks,trustStorePassword=x1]+host:443", "ssl[trustStore=a.jks,trustStorePassword=***]+host:443")]
    [TestCase("authToken=x1 apiKey=x2 clientSecret=x3 keyStorePwd=x4", "authToken=*** apiKey=*** clientSecret=*** keyStorePwd=***")]
    [TestCase("dxfeed.address=host:7300,keyStore=a.jks", "dxfeed.address=host:7300,keyStore=a.jks")]
    [TestCase("password=\"a b\" next", "password=*** next")]
    [TestCase("password='a,b'", "password=***")]
    [TestCase("host:7300[password=a;b)c,login=d]", "host:7300[password=***,login=***]")]
    [TestCase("tls+me:p/ss@host:7300", "tls+***@host:7300")]
    [TestCase("me:pa+ss@host:7300", "***@host:7300")]
    [TestCase("me:p@ss@host:7300", "***@host:7300")]
    [TestCase("dxlink:wss://me:p:ss@host/dxlink-ws", "dxlink:wss://***@host/dxlink-ws")]
    [TestCase("ssl[trustStore=a.jks]+me:x@host:7300", "ssl[trustStore=a.jks]+***@host:7300")]
    [TestCase("(me:x@a:1,b:2)", "(***@a:1,b:2)")]
    [TestCase("me:dGVzdA==@host:7300", "***@host:7300")]
    [TestCase("address=me:x@host:7300", "address=***@host:7300")]
    [TestCase("password = s3cr3t next", "password = *** next")]
    [TestCase("host:7300[user =me, password= s3cr3t]", "host:7300[user =***, password= ***]")]
    [TestCase("a == b", "a == b")]
    public void TheCredentialsAreHiddenByTheirForm(string text, string expected) =>
        Assert.That(DiagnoseSecrets.Redact(text), Is.EqualTo(expected));

    [Test]
    public void TheCredentialsOfTheRunAreHiddenWhereverTheyOccur()
    {
        var secrets = new DiagnoseSecrets(
            new[] { "127.0.0.1:1[login=entitle:SECRETTOKEN42]", "alice:SECRETPASS43@127.0.0.1:2" },
            new Dictionary<string, string> { ["dxfeed.password"] = "SECRETPASS44" });
        Assert.Multiple(() =>
        {
            Assert.That(
                secrets.Mask("Diagnose 127.0.0.1:1[login=entitle:SECRETTOKEN42] Quote AAPL"),
                Is.EqualTo("Diagnose 127.0.0.1:1[login=***] Quote AAPL"));
            Assert.That(
                secrets.Mask("=== Address: alice:SECRETPASS43@127.0.0.1:2"),
                Is.EqualTo("=== Address: ***@127.0.0.1:2"));

            // A value with a blank or a quote is hidden whole: by its value before its key ends it.
            Assert.That(
                new DiagnoseSecrets(
                        new[] { "host:7300[password=pa'ss]" },
                        new Dictionary<string, string> { ["dxfeed.password"] = "my secret" })
                    .Mask("Properties: dxfeed.password=my secret, address host:7300[password=pa'ss]"),
                Is.EqualTo("Properties: dxfeed.password=***, address host:7300[password=***]"));

            // A value out of its place: only the values of the run say that it is a credential.
            Assert.That(
                secrets.Mask("the token SECRETTOKEN42, the passwords SECRETPASS43 and SECRETPASS44"),
                Is.EqualTo("the token ***, the passwords *** and ***"));
        });
    }

    [Test]
    public void TheHostsAndPortsOfAnAddressAreProbed()
    {
        static IEnumerable<(string, int, string?)> Targets(string address) =>
            DiagnoseAddress.Split(address).Select(target => (target.Host, target.Port, target.Skipped));

        Assert.Multiple(() =>
        {
            Assert.That(
                Targets("tls+gzip+me:pw@demo.example.com:7300[login=entitle:xyz]"),
                Is.EqualTo(new[] { ("demo.example.com", 7300, (string?)null) }));
            Assert.That(
                Targets("a.example.com:1,(b.example.com:2,c.example.com:3)[user=u]"),
                Is.EqualTo(new[]
                {
                    ("a.example.com", 1, (string?)null), ("b.example.com", 2, null), ("c.example.com", 3, null),
                }));
            Assert.That(
                Targets("ssl[trustStore=a.jks,trustStorePassword=x]+host.example.com:443"),
                Is.EqualTo(new[] { ("host.example.com", 443, (string?)null) }));
        });
    }

    [TestCase(":7300", "a server address (no host)")]
    [TestCase("tape:file.txt", "not a host:port socket address")]
    [TestCase("dxlink:wss://demo.example.com/dxlink-ws", "not a host:port socket address")]
    [TestCase("host.example.com:7300-7310", "a range of ports")]
    [TestCase("host.example.com", "no port")]
    [TestCase("host.example.com:70000", "the port is out of range")]
    [TestCase("[::1]:7300", "an IPv6 literal is not probed")]
    public void ThePartsThatAreNotHostAndPortAreSkipped(string address, string reason) =>
        Assert.That(DiagnoseAddress.Split(address)[0].Skipped, Is.EqualTo(reason));

    [Test]
    public void TheVerdictFollowsWhatTheRunFound()
    {
        static DiagnoseRunSummary Summary(params (string Type, string Symbol)[] received) => new()
        {
            Types = new List<string> { "Quote", "Trade" },
            Symbols = new List<string> { "AAPL", "IBM" },
            Received = new HashSet<(string, string)>(received),
        };

        var all = Summary(("Quote", "AAPL"), ("Quote", "IBM"), ("Trade", "AAPL"), ("Trade", "IBM"));
        var some = Summary(("Quote", "AAPL"));
        var connected = Summary();
        connected.WasConnected = true;
        var dns = Summary();
        dns.LastErrorCategory = ConnectionErrorCategory.Dns;
        dns.LastErrorText = "connect to x:1 failed (Dns): java.net.UnknownHostException";
        var unresolved = Summary();
        unresolved.NoHostResolved = true;
        var refused = Summary();
        refused.LastErrorCategory = ConnectionErrorCategory.ConnectFailed;
        refused.LastErrorText = "connect to x:1 failed (ConnectFailed): java.net.ConnectException";
        var wildcard = new DiagnoseRunSummary
        {
            Types = new List<string> { "Quote" },
            Symbols = new List<string> { DiagnoseRunSummary.Wildcard },
            Received = new HashSet<(string, string)> { ("Quote", "MSFT") },
        };

        Assert.Multiple(() =>
        {
            Assert.That(DiagnoseVerdict.Compute(all).Kind, Is.EqualTo(DiagnoseVerdictKind.Data));
            Assert.That(DiagnoseVerdict.Compute(wildcard).Kind, Is.EqualTo(DiagnoseVerdictKind.Data));
            var partial = DiagnoseVerdict.Compute(some);
            Assert.That(partial.Kind, Is.EqualTo(DiagnoseVerdictKind.PartialData));
            Assert.That(partial.Missing, Is.EqualTo(new[] { "Quote IBM", "Trade AAPL", "Trade IBM" }));
            Assert.That(DiagnoseVerdict.Compute(connected).Kind, Is.EqualTo(DiagnoseVerdictKind.ConnectedNoData));
            Assert.That(DiagnoseVerdict.Compute(dns).Kind, Is.EqualTo(DiagnoseVerdictKind.CannotResolve));
            Assert.That(DiagnoseVerdict.Compute(unresolved).Kind, Is.EqualTo(DiagnoseVerdictKind.CannotResolve));
            var cannot = DiagnoseVerdict.Compute(refused);
            Assert.That(cannot.Kind, Is.EqualTo(DiagnoseVerdictKind.CannotConnect));
            Assert.That(cannot.Hint, Does.Contain("java.net.ConnectException"));
            Assert.That(DiagnoseVerdict.Compute(Summary()).Kind, Is.EqualTo(DiagnoseVerdictKind.CannotConnect));
        });
    }

    [Test]
    public void TheExitCodeAndTheNameFollowTheVerdict()
    {
        var kinds = Enum.GetValues<DiagnoseVerdictKind>();
        Assert.Multiple(() =>
        {
            Assert.That(kinds.Select(DiagnoseVerdict.ExitCode), Is.EqualTo(new[] { 0, 2, 3, 4, 5 }));
            Assert.That(
                kinds.Select(DiagnoseVerdict.Name),
                Is.EqualTo(new[] { "DATA", "PARTIAL DATA", "CONNECTED, NO DATA", "CANNOT CONNECT", "CANNOT RESOLVE" }));
        });
    }
}

#endif
