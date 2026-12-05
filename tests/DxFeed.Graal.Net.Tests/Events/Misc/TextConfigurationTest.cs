// <copyright file="TextConfigurationTest.cs" company="Devexperts LLC">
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
public class TextConfigurationTest
{
    // 2026-11-30T12:00:01.123Z: the seconds go to the higher 32 bits, the milliseconds to bits 22..31.
    private const long Time = 1796040001123L;
    private const long TimeSequence = (1796040001L << 32) | (123L << 22);

    [Test]
    public void TheConstructorsSetTheSymbolTheTextAndTheVersion()
    {
        Assert.Multiple(() =>
        {
            var empty = new TextConfiguration();
            Assert.That(empty.EventSymbol, Is.Null);
            Assert.That(empty.Text, Is.Null);
            Assert.That(empty.Version, Is.Zero);
            Assert.That(empty.TimeSequence, Is.Zero);

            var withSymbol = new TextConfiguration("IBM");
            Assert.That(withSymbol.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withSymbol.Text, Is.Null);

            var withText = new TextConfiguration("IBM", "config");
            Assert.That(withText.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withText.Text, Is.EqualTo("config"));
            Assert.That(withText.Version, Is.Zero);

            var withVersion = new TextConfiguration("IBM", "config", 7);
            Assert.That(withVersion.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withVersion.Text, Is.EqualTo("config"));
            Assert.That(withVersion.Version, Is.EqualTo(7));
        });
    }

    [Test]
    public void TheTimeAndTheSequenceArePackedIntoTheTimeSequence()
    {
        var configuration = new TextConfiguration { Time = Time, Sequence = 6 };

        Assert.Multiple(() =>
        {
            Assert.That(configuration.TimeSequence, Is.EqualTo(TimeSequence | 6));
            Assert.That(configuration.Time, Is.EqualTo(Time));
            Assert.That(configuration.Sequence, Is.EqualTo(6));
        });
    }

    [TestCase(-1)]
    [TestCase(TextConfiguration.MaxSequence + 1)]
    public void ASequenceOutOfRangeThrowsAndChangesNothing(int sequence)
    {
        var configuration = new TextConfiguration { Time = Time, Sequence = 6 };

        Assert.Throws<ArgumentException>(() => configuration.Sequence = sequence);
        Assert.That(configuration.TimeSequence, Is.EqualTo(TimeSequence | 6));
    }

    [Test]
    public void ToStringShowsTheFields()
    {
        var configuration = new TextConfiguration("IBM", "config", 7) { Sequence = 6 };

        Assert.Multiple(() =>
        {
            Assert.That(configuration.ToString(), Does.StartWith("TextConfiguration{IBM, eventTime=")
                .And.Contains(", sequence=6, version=7, text='config'}"));
            Assert.That(new TextConfiguration().ToString(), Does.Contain("text='null'"));
        });
    }

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(TextConfiguration)));

    [Test]
    public void APublishedConfigurationIsReceivedWithAllItsFields()
    {
        const string Text = "Saé😀 конфигурация\nwith a line break";
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(TextConfiguration));
        var received = new BlockingCollection<TextConfiguration>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<TextConfiguration>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM", "MSFT");

        endpoint.GetPublisher().PublishEvents(
            new TextConfiguration("IBM", Text, 7) { Time = Time, Sequence = 6 },
            new TextConfiguration("MSFT"));

        var configurations = new Dictionary<string, TextConfiguration>();
        while (configurations.Count < 2 && received.TryTake(out var configuration, TimeSpan.FromSeconds(10)))
        {
            configurations[configuration.EventSymbol!] = configuration;
        }

        Assert.That(configurations.Keys, Is.EquivalentTo(new[] { "IBM", "MSFT" }), "Not every event was received");
        Assert.Multiple(() =>
        {
            Assert.That(configurations["IBM"].Time, Is.EqualTo(Time));
            Assert.That(configurations["IBM"].Sequence, Is.EqualTo(6));
            Assert.That(configurations["IBM"].Version, Is.EqualTo(7));
            Assert.That(configurations["IBM"].Text, Is.EqualTo(Text));
            Assert.That(configurations["MSFT"].TimeSequence, Is.Zero);
            Assert.That(configurations["MSFT"].Version, Is.Zero);
            Assert.That(configurations["MSFT"].Text, Is.Null);
        });
    }

    [Test]
    public void TheLastConfigurationIsTheLastEvent()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        var feed = endpoint.GetFeed();
        using var subscription = feed.CreateSubscription(typeof(TextConfiguration));
        var received = new BlockingCollection<TextConfiguration>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<TextConfiguration>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM");

        endpoint.GetPublisher().PublishEvents(new TextConfiguration("IBM", "first", 1));
        endpoint.GetPublisher().PublishEvents(new TextConfiguration("IBM", "second", 2));
        while (received.TryTake(out var configuration, TimeSpan.FromSeconds(10)) && configuration.Version < 2)
        {
        }

        var last = feed.GetLastEvent(new TextConfiguration("IBM"));
        Assert.Multiple(() =>
        {
            Assert.That(last.Text, Is.EqualTo("second"));
            Assert.That(last.Version, Is.EqualTo(2));
        });
    }
}
