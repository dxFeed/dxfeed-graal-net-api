// <copyright file="DXEndpointConnectorsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Globalization;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Features;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// Checks the message connectors of an endpoint and its connection errors on loopback connections.
/// </summary>
[TestFixture]
public class DXEndpointConnectorsTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Test]
    public void ANewEndpointHasNoConnectors()
    {
        using var endpoint = Create(Role.Feed);
        Assert.Multiple(() =>
        {
            Assert.That(endpoint.GetConnectors(), Is.Empty);
            Assert.That(endpoint.GetLastConnectionError(), Is.Null);
        });
    }

    [Test]
    public void AClientAndAServerSocketShowTheirConnectionAndTraffic()
    {
        var port = TestNetwork.GetFreePort();
        using var publisher = Create(Role.Publisher).Connect($":{port}[bindAddr=127.0.0.1]");
        var server = WaitFor(publisher, c => c.State == MessageConnectorState.Connected);
        Assert.Multiple(() =>
        {
            Assert.That(server.Kind, Is.EqualTo(MessageConnectorKind.ServerSocket));
            Assert.That(server.Address, Does.Contain(port.ToString(CultureInfo.InvariantCulture)));
            Assert.That(server.CurrentAddresses, Is.Empty);
            Assert.That(server.IsActive, Is.True);
        });

        using var feed = Create(Role.Feed).Connect($"127.0.0.1:{port}");
        var client = WaitFor(feed, c => c.ConnectionCount == 1 && c.CurrentAddresses.Count > 0);
        Assert.Multiple(() =>
        {
            Assert.That(client.Kind, Is.EqualTo(MessageConnectorKind.ClientSocket));
            Assert.That(client.State, Is.EqualTo(MessageConnectorState.Connected));
            Assert.That(client.IsActive, Is.True);
            Assert.That(client.Address, Is.EqualTo($"127.0.0.1:{port}"));
            Assert.That(client.CurrentAddresses, Has.Some.Contains(port.ToString(CultureInfo.InvariantCulture)));
            Assert.That(client.Name, Is.Not.Empty);
            Assert.That(client.ToString(), Does.Contain("ClientSocket").And.Contain(client.Name));
        });

        WaitFor(publisher, c => c.ConnectionCount == 1);

        // A subscription and published events make records flow from the publisher to the feed.
        using var subscription = feed.GetFeed().CreateSubscription(typeof(Quote));
        subscription.AddSymbols("A");
        var stopwatch = Stopwatch.StartNew();
        MessageConnectorInfo withRecords;
        while (true)
        {
            publisher.GetPublisher().PublishEvents(new Quote("A"));
            withRecords = feed.GetConnectors()[0];
            if (withRecords.Statistics.ReadDataRecords > 0 || stopwatch.Elapsed > Timeout)
            {
                break;
            }

            Thread.Sleep(50);
        }

        Assert.Multiple(() =>
        {
            Assert.That(withRecords.Statistics.ReadDataRecords, Is.GreaterThan(0));
            Assert.That(withRecords.Statistics.ReadBytes, Is.GreaterThan(0));
            Assert.That(withRecords.Statistics.WrittenBytes, Is.GreaterThan(0));
            Assert.That(withRecords.IoStatistics, Is.Not.Null);
            Assert.That(withRecords.IoStatistics!.ReadBytes, Is.GreaterThan(0));
            Assert.That(withRecords.LastError, Is.Null);
        });
    }

    [Test]
    public void ARefusedConnectIsAConnectFailedError()
    {
        var port = TestNetwork.GetFreePort();
        using var feed = Create(Role.Feed).Connect($"127.0.0.1:{port}");

        var connector = WaitFor(feed, c => c.LastError != null);
        var error = connector.LastError!;
        var endpointError = feed.GetLastConnectionError();
        Assert.Multiple(() =>
        {
            Assert.That(error.Category, Is.EqualTo(ConnectionErrorCategory.ConnectFailed));
            Assert.That(error.Dropped, Is.False);
            Assert.That(error.Address, Does.Contain(port.ToString(CultureInfo.InvariantCulture)));
            Assert.That(error.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(error.Time, Is.GreaterThan(DateTimeOffset.UtcNow - TimeSpan.FromMinutes(5)));
            Assert.That(connector.State, Is.Not.EqualTo(MessageConnectorState.Connected));
            Assert.That(endpointError, Is.Not.Null);
            Assert.That(endpointError!.Category, Is.EqualTo(ConnectionErrorCategory.ConnectFailed));
            Assert.That(endpointError.Address, Does.Contain(port.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void ASnapshotDoesNotChange()
    {
        var port = TestNetwork.GetFreePort();
        using var feed = Create(Role.Feed).Connect($"127.0.0.1:{port}");
        var connectors = feed.GetConnectors();
        var before = connectors[0].ToString();

        feed.Disconnect();

        Assert.Multiple(() =>
        {
            Assert.That(connectors, Has.Count.EqualTo(1));
            Assert.That(connectors[0].ToString(), Is.EqualTo(before));
        });
    }

    [Test]
    public void DisconnectAndCloseLeaveNoConnectors()
    {
        var port = TestNetwork.GetFreePort();
        using var feed = Create(Role.Feed).Connect($"127.0.0.1:{port}");
        Assert.That(feed.GetConnectors(), Has.Count.EqualTo(1));
        feed.Disconnect();
        Assert.That(feed.GetConnectors(), Is.Empty);

        feed.Connect($"127.0.0.1:{port}");
        Assert.That(feed.GetConnectors(), Has.Count.EqualTo(1));
        feed.Close();
        Assert.That(feed.GetConnectors(), Is.Empty);
    }

    [Test]
    public void ALibraryWithoutConnectorsThrows()
    {
        using var feed = Create(Role.Feed);
        var features = new FeatureNative(_ => false);
        Assert.Multiple(() =>
        {
            Assert.That(
                () => feed.GetConnectors(features),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("message_connectors"));
            Assert.That(
                () => feed.GetLastConnectionError(features),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("connection_errors"));
        });
    }

    [Test]
    public void ALibraryWithAnotherAdvancedRevisionThrowsForTheLastConnectionError()
    {
        using var feed = Create(Role.Feed);
        Assert.That(
            () => feed.GetLastConnectionError(new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision + 1)),
            Throws.TypeOf<NotSupportedException>().With.Message.Contains("revision"));
    }

    [Test]
    public void TheUnsupportedPartsOfASnapshotAreNull()
    {
        var port = TestNetwork.GetFreePort();
        using var feed = Create(Role.Feed).Connect($"127.0.0.1:{port}");
        WaitFor(feed, c => c.LastError != null);

        var withoutIo = feed.GetConnectors(
            new FeatureNative(name => name != FeatureNative.MessageConnectorIoStatistics));
        var withoutErrors = feed.GetConnectors(
            new FeatureNative(name => name != FeatureNative.ConnectionErrors));
        var otherRevision = feed.GetConnectors(
            new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision + 1));

        Assert.Multiple(() =>
        {
            Assert.That(withoutIo[0].IoStatistics, Is.Null);
            Assert.That(withoutIo[0].LastError, Is.Not.Null);
            Assert.That(withoutErrors[0].IoStatistics, Is.Not.Null);
            Assert.That(withoutErrors[0].LastError, Is.Null);
            Assert.That(otherRevision[0].LastError, Is.Null);
            Assert.That(otherRevision[0].ToString(), Does.Contain("lastError = null"));
        });
    }

    private static MessageConnectorInfo WaitFor(DXEndpoint endpoint, Func<MessageConnectorInfo, bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            var connectors = endpoint.GetConnectors();
            if (connectors.Count == 1 && condition(connectors[0]))
            {
                return connectors[0];
            }

            if (stopwatch.Elapsed > Timeout)
            {
                Assert.Fail($"The connector did not reach the expected state in {Timeout}: " +
                            string.Join("; ", connectors));
            }

            Thread.Sleep(50);
        }
    }
}
