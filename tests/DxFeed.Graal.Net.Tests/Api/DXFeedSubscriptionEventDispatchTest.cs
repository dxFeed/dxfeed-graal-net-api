// <copyright file="DXFeedSubscriptionEventDispatchTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Market;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// The delivery of a native batch of events to the listeners of a <see cref="DXFeedSubscription"/>: the batch is
/// passed to the wrapper of the native listener as the native library passes it.
/// </summary>
[TestFixture]
[NonParallelizable] // Swaps Console.Error.
public class DXFeedSubscriptionEventDispatchTest
{
    private const string Secret = "secret-in-the-message";

    // No mapper has this event code; no other test uses it, since the first report of each code is written once
    // per process.
    private const EventCodeNative UnknownEventCode = (EventCodeNative)250;

    private TextWriter _originalError = null!;
    private StringWriter _error = null!;

    [SetUp]
    public void SetUp()
    {
        _originalError = Console.Error;
        _error = new StringWriter();
        Console.SetError(TextWriter.Synchronized(_error));
    }

    [TearDown]
    public void TearDown()
    {
        Console.SetError(_originalError);
        _error.Dispose();
    }

    [Test]
    public unsafe void ListenerThatThrowsDoesNotStopTheOthers()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));
        var received = new List<IEventType>();
        sub.AddEventListener(_ => throw new InvalidOperationException(Secret));
        sub.AddEventListener(events => received.AddRange(events));

        var quotes = new[] { NewQuote(1), NewQuote(2) };
        fixed (QuoteNative* q = quotes)
        {
            var elements = stackalloc EventTypeNative*[] { (EventTypeNative*)&q[0], (EventTypeNative*)&q[1] };
            var list = new ListNative<EventTypeNative> { Size = 2, Elements = elements };
            sub.EventListenerFuncWrapper(0, &list, 0);
        }

        var error = _error.ToString();

        Assert.Multiple(() =>
        {
            Assert.That(received, Has.Count.EqualTo(2));
            Assert.That(received.Cast<Quote>().Select(e => e.BidPrice), Is.EqualTo(new[] { 1.0, 2.0 }));
            Assert.That(error, Does.Contain(typeof(InvalidOperationException).FullName));
            Assert.That(error, Does.Not.Contain(Secret));
        });
    }

    [Test]
    public unsafe void UnmappableEventsAreSkippedAndTheOthersDelivered()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));
        var batches = new List<List<IEventType>>();
        sub.AddEventListener(events => batches.Add(events.ToList()));

        var quotes = new[] { NewQuote(1), NewQuote(2) };
        var unknown = new EventTypeNative { EventCode = UnknownEventCode };
        var orderBase = new EventTypeNative { EventCode = EventCodeNative.OrderBase };
        fixed (QuoteNative* q = quotes)
        {
            var elements = stackalloc EventTypeNative*[]
            {
                &unknown, (EventTypeNative*)&q[0], &orderBase, (EventTypeNative*)&q[1], &unknown,
            };
            var list = new ListNative<EventTypeNative> { Size = 5, Elements = elements };
            var onlyUnknown = stackalloc EventTypeNative*[] { &unknown };
            var unknownList = new ListNative<EventTypeNative> { Size = 1, Elements = onlyUnknown };
            sub.EventListenerFuncWrapper(0, &list, 0);
            sub.EventListenerFuncWrapper(0, &unknownList, 0);
            sub.EventListenerFuncWrapper(0, &list, 0);
        }

        var error = _error.ToString();

        var reportOfUnknown = $"(event code {(int)UnknownEventCode})";
        Assert.Multiple(() =>
        {
            // The batch of unmappable events only is not delivered.
            Assert.That(batches, Has.Count.EqualTo(2));
            Assert.That(batches.Select(b => b.Cast<Quote>().Select(e => e.BidPrice)), Has.All.EqualTo(new[] { 1.0, 2.0 }));

            // The first event of each code that cannot be mapped is reported, once.
            Assert.That(CountOf(error, reportOfUnknown), Is.EqualTo(1));
            Assert.That(error, Does.Contain(typeof(ArgumentException).FullName));
        });
    }

    private static QuoteNative NewQuote(double bidPrice) =>
        new() { EventType = new EventTypeNative { EventCode = EventCodeNative.Quote }, BidPrice = bidPrice };

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal);
             i >= 0;
             i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            ++count;
        }

        return count;
    }
}
