// <copyright file="TextMessageTest.cs" company="Devexperts LLC">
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
public class TextMessageTest
{
    // 2026-11-30T12:00:01.123Z: the seconds go to the higher 32 bits, the milliseconds to bits 22..31.
    private const long Time = 1796040001123L;
    private const long TimeSequence = (1796040001L << 32) | (123L << 22);

    [Test]
    public void TheConstructorsSetTheSymbolTheTimeAndTheText()
    {
        Assert.Multiple(() =>
        {
            var empty = new TextMessage();
            Assert.That(empty.EventSymbol, Is.Null);
            Assert.That(empty.Text, Is.Null);
            Assert.That(empty.TimeSequence, Is.Zero);

            var withSymbol = new TextMessage("IBM");
            Assert.That(withSymbol.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withSymbol.Text, Is.Null);

            var withText = new TextMessage("IBM", "hello");
            Assert.That(withText.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withText.Text, Is.EqualTo("hello"));
            Assert.That(withText.Time, Is.Zero);

            var withTime = new TextMessage("IBM", Time, "hello");
            Assert.That(withTime.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withTime.Time, Is.EqualTo(Time));
            Assert.That(withTime.Text, Is.EqualTo("hello"));
        });
    }

    [Test]
    public void TheTimeAndTheSequenceArePackedIntoTheTimeSequence()
    {
        var message = new TextMessage { Time = Time, Sequence = 6 };

        Assert.Multiple(() =>
        {
            Assert.That(message.TimeSequence, Is.EqualTo(TimeSequence | 6));
            Assert.That(message.Time, Is.EqualTo(Time));
            Assert.That(message.Sequence, Is.EqualTo(6));
        });

        message.Time = Time + 1000;
        message.Sequence = TextMessage.MaxSequence;
        Assert.Multiple(() =>
        {
            Assert.That(message.Time, Is.EqualTo(Time + 1000));
            Assert.That(message.Sequence, Is.EqualTo(TextMessage.MaxSequence));
        });

        message.TimeSequence = TimeSequence | 7;
        Assert.Multiple(() =>
        {
            Assert.That(message.Time, Is.EqualTo(Time));
            Assert.That(message.Sequence, Is.EqualTo(7));
        });
    }

    [Test]
    public void ATimeBeforeTheEpochKeepsItsMilliseconds()
    {
        var message = new TextMessage { Time = -1, Sequence = 5 };

        Assert.Multiple(() =>
        {
            Assert.That(message.Time, Is.EqualTo(-1));
            Assert.That(message.Sequence, Is.EqualTo(5));
        });
    }

    [TestCase(-1)]
    [TestCase(TextMessage.MaxSequence + 1)]
    public void ASequenceOutOfRangeThrowsAndChangesNothing(int sequence)
    {
        var message = new TextMessage { Time = Time, Sequence = 6 };

        Assert.Throws<ArgumentException>(() => message.Sequence = sequence);
        Assert.That(message.TimeSequence, Is.EqualTo(TimeSequence | 6));
    }

    [Test]
    public void ToStringShowsTheFields()
    {
        var message = new TextMessage("IBM", "hello") { Sequence = 6 };

        Assert.Multiple(() =>
        {
            Assert.That(message.ToString(), Does.StartWith("TextMessage{IBM, eventTime=")
                .And.Contains(", sequence=6, text='hello'}"));
            Assert.That(new TextMessage().ToString(), Does.Contain("text='null'"));
        });
    }

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(TextMessage)));

    [Test]
    public void APublishedMessageIsReceivedWithAllItsFields()
    {
        const string Text = "Saé😀 text\nwith a line break";
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(TextMessage));
        var received = new BlockingCollection<TextMessage>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<TextMessage>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM", "MSFT");

        endpoint.GetPublisher().PublishEvents(new List<IEventType>
        {
            new TextMessage("IBM", Time, Text) { Sequence = 6 },
            new TextMessage("MSFT"),
        });

        var messages = new Dictionary<string, TextMessage>();
        while (messages.Count < 2 && received.TryTake(out var message, TimeSpan.FromSeconds(10)))
        {
            messages[message.EventSymbol!] = message;
        }

        Assert.That(messages.Keys, Is.EquivalentTo(new[] { "IBM", "MSFT" }), "Not every message was received");
        Assert.Multiple(() =>
        {
            Assert.That(messages["IBM"].Time, Is.EqualTo(Time));
            Assert.That(messages["IBM"].Sequence, Is.EqualTo(6));
            Assert.That(messages["IBM"].Text, Is.EqualTo(Text));
            Assert.That(messages["MSFT"].TimeSequence, Is.Zero);
            Assert.That(messages["MSFT"].Text, Is.Null);
        });
    }

    [Test]
    public void TheMessagesAreNotConflated()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(TextMessage));
        var received = new BlockingCollection<string?>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<TextMessage>())
            {
                received.Add(e.Text);
            }
        });
        subscription.AddSymbols("IBM");

        var texts = Enumerable.Range(0, 100).Select(i => "message " + i).ToList();
        endpoint.GetPublisher().PublishEvents(texts.Select(t => (IEventType)new TextMessage("IBM", t)).ToList());

        var receivedTexts = new List<string?>();
        while (receivedTexts.Count < texts.Count && received.TryTake(out var text, TimeSpan.FromSeconds(10)))
        {
            receivedTexts.Add(text);
        }

        Assert.That(receivedTexts, Is.EqualTo(texts));
    }
}
