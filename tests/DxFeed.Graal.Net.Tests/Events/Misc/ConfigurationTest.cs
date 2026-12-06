// <copyright file="ConfigurationTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Misc;

namespace DxFeed.Graal.Net.Tests.Events.Misc;

[TestFixture]
public class ConfigurationTest
{
    [Test]
    public void TheConstructorsSetTheSymbolTheAttachmentAndTheVersion()
    {
        Assert.Multiple(() =>
        {
            var empty = new Configuration();
            Assert.That(empty.EventSymbol, Is.Null);
            Assert.That(empty.EventTime, Is.Zero);
            Assert.That(empty.Attachment, Is.Null);
            Assert.That(empty.Version, Is.Zero);

            var withSymbol = new Configuration("IBM");
            Assert.That(withSymbol.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withSymbol.Attachment, Is.Null);

            var withAttachment = new Configuration("IBM", "config");
            Assert.That(withAttachment.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withAttachment.Attachment, Is.EqualTo("config"));
            Assert.That(withAttachment.Version, Is.Zero);

            var withVersion = new Configuration("IBM", "config", 7);
            Assert.That(withVersion.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withVersion.Attachment, Is.EqualTo("config"));
            Assert.That(withVersion.Version, Is.EqualTo(7));
        });
    }

    [Test]
    public void ToStringShowsTheFieldsAsJavaDoes()
    {
        var configuration = new Configuration("IBM", "config", -7);

        Assert.Multiple(() =>
        {
            Assert.That(configuration.ToString(), Does.StartWith("Configuration{IBM, eventTime=")
                .And.EndWith(", version=-7, attachment=config}"));
            Assert.That(new Configuration().ToString(), Does.StartWith("Configuration{null, eventTime=")
                .And.EndWith(", attachment=null}"));
        });
    }

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(Configuration)));

    [Test]
    public void APublishedConfigurationIsReceivedWithAllItsFields()
    {
        const string Attachment = "Saé😀 конфигурация\nwith a line break";
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Configuration));
        var received = new BlockingCollection<Configuration>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<Configuration>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM", "MSFT", "AAPL");

        endpoint.GetPublisher().PublishEvents(
            new Configuration("IBM", Attachment, 7),
            new Configuration("MSFT"),
            new Configuration("AAPL", string.Empty));

        var configurations = new Dictionary<string, Configuration>();
        while (configurations.Count < 3 && received.TryTake(out var configuration, TimeSpan.FromSeconds(10)))
        {
            configurations[configuration.EventSymbol!] = configuration;
        }

        Assert.That(configurations.Keys, Is.EquivalentTo(new[] { "IBM", "MSFT", "AAPL" }), "Not every event was received");
        Assert.Multiple(() =>
        {
            Assert.That(configurations["IBM"].Version, Is.EqualTo(7));
            Assert.That(configurations["IBM"].Attachment, Is.EqualTo(Attachment));
            Assert.That(configurations["MSFT"].Version, Is.Zero);
            Assert.That(configurations["MSFT"].Attachment, Is.Null);
            Assert.That(configurations["AAPL"].Attachment, Is.Empty);
        });
    }

    [Test]
    public void TheLastConfigurationIsTheLastEvent()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        var feed = endpoint.GetFeed();
        using var subscription = feed.CreateSubscription(typeof(Configuration));
        var received = new BlockingCollection<Configuration>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<Configuration>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM");

        endpoint.GetPublisher().PublishEvents(new Configuration("IBM", "first", 1));
        endpoint.GetPublisher().PublishEvents(new Configuration("IBM", "second", 2));
        while (received.TryTake(out var configuration, TimeSpan.FromSeconds(10)) && configuration.Version < 2)
        {
        }

        var last = feed.GetLastEvent(new Configuration("IBM"));
        Assert.Multiple(() =>
        {
            Assert.That(last.Attachment, Is.EqualTo("second"));
            Assert.That(last.Version, Is.EqualTo(2));
        });
    }
}
