// <copyright file="SecretsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the masking of the credentials of the address in what the tool prints and writes. The secrets are fakes.
/// </summary>
[TestFixture]
public class SecretsTest
{
    [TestCase(
        "127.0.0.1:1[login=entitle:SECRETTOKEN42]",
        "127.0.0.1:1[login=entitle:***]")]
    [TestCase(
        "127.0.0.1:1[login=SECRETTOKEN42]",
        "127.0.0.1:1[login=***]")]
    [TestCase(
        "127.0.0.1:1[user=alice,password=SECRETPASS42]",
        "127.0.0.1:1[user=alice,password=***]")]
    [TestCase(
        "alice:SECRETPASS43@127.0.0.1:1",
        "alice:***@127.0.0.1:1")]
    [TestCase(
        ":7777[auth=alice:SECRETPASS44]",
        ":7777[auth=alice:***]")]
    [TestCase(
        "dxlink:wss://host.example/dxlink-ws[login=dxlink:SECRETTOKEN45]",
        "dxlink:wss://host.example/dxlink-ws[login=dxlink:***]")]
    [TestCase(
        "dxlink:wss://alice:SECRETPASS46@host.example/dxlink-ws",
        "dxlink:wss://alice:***@host.example/dxlink-ws")]
    [TestCase(
        "dxlink:wss://host.example/dxlink-ws?token=SECRETTOKEN47&x=1",
        "dxlink:wss://host.example/dxlink-ws?token=***&x=1")]
    [TestCase(
        "127.0.0.1:1[token=SECRETTOKEN48]",
        "127.0.0.1:1[token=***]")]
    [TestCase(
        "tls+127.0.0.1:1[tls,trustStore=store.jks,trustStorePassword=SECRETPASS49]",
        "tls+127.0.0.1:1[tls,trustStore=store.jks,trustStorePassword=***]")]
    [TestCase(
        "(127.0.0.1:1[login=entitle:SECRETTOKEN50])(alice:SECRETPASS51@127.0.0.1:2)",
        "(127.0.0.1:1[login=entitle:***])(alice:***@127.0.0.1:2)")]
    [TestCase(
        "127.0.0.1:1,alice:SECRETPASS52@127.0.0.1:2[user=bob,password=SECRETPASS53]",
        "127.0.0.1:1,alice:***@127.0.0.1:2[user=bob,password=***]")]
    [TestCase(
        "(dxlink:wss://alice:SECRETPASS54@host.example/ws)(127.0.0.1:2[login=entitle:SECRETTOKEN55])",
        "(dxlink:wss://alice:***@host.example/ws)(127.0.0.1:2[login=entitle:***])")]
    public void TheCredentialsOfAnAddressAreMasked(string address, string expected) =>
        Assert.That(new NetTestSecrets(new[] { address }).MaskAddress(address), Is.EqualTo(expected));

    [TestCase("127.0.0.1:7700")]
    [TestCase(":7700[bindAddr=127.0.0.1]")]
    [TestCase("tape:out.qds[format=binary,saveAs=Trade]")]
    [TestCase("dxlink:wss://host.example/dxlink-ws")]
    [TestCase("AAPL@127.0.0.1:1")]
    [TestCase("(127.0.0.1:1)(127.0.0.1:2[user=alice])")]
    public void AnAddressWithoutCredentialsIsUnchanged(string address)
    {
        var secrets = new NetTestSecrets(new[] { address });
        Assert.Multiple(() =>
        {
            Assert.That(secrets.Values, Is.Empty);
            Assert.That(secrets.MaskAddress(address), Is.EqualTo(address));
        });
    }

    [Test]
    public void EveryOccurrenceOfACollectedValueInAFreeTextIsMasked()
    {
        var secrets = new NetTestSecrets(new[] { "alice:SECRETPASS43@127.0.0.1:1[login=entitle:SECRETTOKEN42]" });
        Assert.Multiple(() =>
        {
            Assert.That(secrets.Values, Is.EqualTo(new[] { "SECRETTOKEN42", "SECRETPASS43" }));
            Assert.That(
                secrets.Mask("Invalid filter: \"alice:SECRETPASS43\"; token SECRETTOKEN42, again SECRETTOKEN42"),
                Is.EqualTo("Invalid filter: \"alice:***\"; token ***, again ***"));
            Assert.That(secrets.Mask("nothing to hide"), Is.EqualTo("nothing to hide"));
        });
    }

    [Test]
    public void AnotherAddressIsMaskedByItsOwnCredentialsAndByTheCollectedValues()
    {
        // A connector of the endpoint reports an address of its own, which may differ from the address of the run.
        var secrets = new NetTestSecrets(new[] { "127.0.0.1:1[login=entitle:SECRETTOKEN42]" });
        Assert.Multiple(() =>
        {
            Assert.That(
                secrets.MaskAddress("127.0.0.1:1[password=SECRETPASS44,token=SECRETTOKEN42]"),
                Is.EqualTo("127.0.0.1:1[password=***,token=***]"));
            Assert.That(secrets.MaskAddress("SECRETTOKEN42"), Is.EqualTo("***"));
        });
    }

    [Test]
    public void ThePropertiesWithTheNameOfACredentialAreCollected()
    {
        var secrets = NetTestSecrets.OfArguments(new[]
        {
            "c", "127.0.0.1:1", "-Ddxfeed.password=SECRETPASS45", "-Ddxfeed.user=alice", "-S", "10",
        });
        Assert.Multiple(() =>
        {
            Assert.That(secrets.Values, Is.EqualTo(new[] { "SECRETPASS45" }));
            Assert.That(secrets.Mask("-Ddxfeed.password=SECRETPASS45"), Is.EqualTo("-Ddxfeed.password=***"));
        });
    }

    [Test]
    public void AUsageErrorThatQuotesTheAddressMasksItsCredentials()
    {
        var result = new NetTestParser(_ => true).Parse(new[]
        {
            "c", "127.0.0.1:1[login=entitle:SECRETTOKEN42]", "alice:SECRETPASS43@127.0.0.1:2", "-S", "10",
        });
        Assert.That(result, Is.TypeOf<NetTestUsageError>());
        var line = ((NetTestUsageError)result).FirstLine;
        Assert.Multiple(() =>
        {
            Assert.That(line, Does.Contain("[login=entitle:***]"));
            Assert.That(line, Does.Contain("alice:***@127.0.0.1:2"));
            Assert.That(line, Does.Not.Contain("SECRET"));
        });
    }

    [Test]
    public void TheSummaryMasksTheAddressTheArgumentsAndTheError()
    {
        var parsed = new NetTestParser(_ => true).Parse(new[]
        {
            "c", "alice:SECRETPASS43@127.0.0.1:1[login=entitle:SECRETTOKEN42]", "-S", "10",
            "-Ddxfeed.password=SECRETPASS44",
        });
        var settings = ((NetTestRunRequest)parsed).Settings;
        var result = new NetTestRunResult
        {
            Status = NetTestStatus.Error,
            Error = "Invalid filter: \"alice:SECRETPASS43\"",
            Report = new NetTestRunReport { StartEpochNanos = 1_000_000_000, EndEpochNanos = 2_000_000_000 },
        };
        var text = Encoding.UTF8.GetString(
            NetTestSummary.Format(settings, new NetTestToolInfo(null, null, null, null, null), result));
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Not.Contain("SECRET"));
            Assert.That(text, Does.Contain("\"address\": \"alice:***@127.0.0.1:1[login=entitle:***]\""));
            Assert.That(text, Does.Contain("\"error\": \"Invalid filter: \\u0022alice:***\\u0022\""));
            Assert.That(text, Does.Contain("\"-Ddxfeed.password=***\""));
        });
    }
}

#endif
