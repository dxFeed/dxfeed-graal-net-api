// <copyright file="MessageTest.cs" company="Devexperts LLC">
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
public class MessageTest
{
    [Test]
    public void TheConstructorsSetTheSymbolAndTheAttachment()
    {
        Assert.Multiple(() =>
        {
            var empty = new Message();
            Assert.That(empty.EventSymbol, Is.Null);
            Assert.That(empty.EventTime, Is.Zero);
            Assert.That(empty.Attachment, Is.Null);

            var withSymbol = new Message("IBM");
            Assert.That(withSymbol.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withSymbol.Attachment, Is.Null);

            var withAttachment = new Message("IBM", "hello");
            Assert.That(withAttachment.EventSymbol, Is.EqualTo("IBM"));
            Assert.That(withAttachment.Attachment, Is.EqualTo("hello"));
        });
    }

    [Test]
    public void ToStringShowsTheFields()
    {
        var message = new Message("IBM", "hello");

        Assert.Multiple(() =>
        {
            Assert.That(message.ToString(), Does.StartWith("Message{IBM, eventTime=")
                .And.EndWith(", attachment=hello}"));
            Assert.That(new Message().ToString(), Does.StartWith("Message{null, eventTime=")
                .And.EndWith(", attachment=null}"));
        });
    }

    [Test]
    public void TheEndpointKnowsTheEventType() =>
        Assert.That(DXEndpoint.GetEventTypes(), Does.Contain(typeof(Message)));

    [Test]
    public void APublishedMessageIsReceivedWithAllItsFields()
    {
        const string Attachment = "Saé😀 attachment\nwith a line break";
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Message));
        var received = new BlockingCollection<Message>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<Message>())
            {
                received.Add(e);
            }
        });
        subscription.AddSymbols("IBM", "MSFT", "AAPL");

        endpoint.GetPublisher().PublishEvents(new List<IEventType>
        {
            new Message("IBM", Attachment),
            new Message("MSFT"),
            new Message("AAPL", string.Empty),
        });

        var messages = new Dictionary<string, Message>();
        while (messages.Count < 3 && received.TryTake(out var message, TimeSpan.FromSeconds(10)))
        {
            messages[message.EventSymbol!] = message;
        }

        Assert.That(messages.Keys, Is.EquivalentTo(new[] { "IBM", "MSFT", "AAPL" }), "Not every message was received");
        Assert.Multiple(() =>
        {
            Assert.That(messages["IBM"].Attachment, Is.EqualTo(Attachment));
            Assert.That(messages["MSFT"].Attachment, Is.Null);
            Assert.That(messages["AAPL"].Attachment, Is.Empty);
        });
    }

    [Test]
    public void TheMessagesAreNotConflated()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Message));
        var received = new BlockingCollection<string?>();
        subscription.AddEventListener(events =>
        {
            foreach (var e in events.OfType<Message>())
            {
                received.Add(e.Attachment);
            }
        });
        subscription.AddSymbols("IBM");

        var attachments = Enumerable.Range(0, 100).Select(i => "message " + i).ToList();
        endpoint.GetPublisher().PublishEvents(attachments.Select(a => (IEventType)new Message("IBM", a)).ToList());

        var receivedAttachments = new List<string?>();
        while (receivedAttachments.Count < attachments.Count &&
               received.TryTake(out var attachment, TimeSpan.FromSeconds(10)))
        {
            receivedAttachments.Add(attachment);
        }

        Assert.That(receivedAttachments, Is.EqualTo(attachments));
    }
}
