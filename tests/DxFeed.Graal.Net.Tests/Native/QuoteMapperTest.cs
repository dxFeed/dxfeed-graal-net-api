// <copyright file="QuoteMapperTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Market;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class QuoteMapperTest
{
    // From dxfeed-graal-native-sdk docs/wrapper-guide/nettest/pool-vectors.json at 3869fdf (quote_time):
    // time_ms, nano_part, sequence, bid and ask time as published, time_millis_sequence as published,
    // bid and ask time as received (whole seconds).
    private static readonly object[][] QuoteTimeVectors =
    {
        new object[] { 1763380800123L, 456789, 0, 1763380800123L, 0x1EC00000, 1763380800000L },
        new object[] { 1763380800999L, 999999, 4194303, 1763380800999L, unchecked((int)0xF9FFFFFF), 1763380800000L },
        new object[] { 1763380801000L, 0, 0, 1763380801000L, 0x00000000, 1763380801000L },
        new object[] { 1700000000000L, 0, 12345, 1700000000000L, 0x00003039, 1700000000000L },
    };

    [Test]
    public unsafe void ReceivedQuoteKeepsMilliseconds()
    {
        var native = new QuoteNative
        {
            TimeMillisSequence = 0x1EC00000,
            BidTime = 1763380800000L,
            AskTime = 1763380800000L,
        };
        var mapper = new QuoteMapper();
        var quote = (Quote)mapper.FromNative((EventTypeNative*)&native);
        Assert.That(quote.Time, Is.EqualTo(1763380800123L));

        var filled = new Quote();
        mapper.FillFromNative((EventTypeNative*)&native, filled);
        Assert.That(filled.Time, Is.EqualTo(1763380800123L));
    }

    [TestCaseSource(nameof(QuoteTimeVectors))]
    public unsafe void ReceivedQuoteTimeVector(
        long timeMs, int nanoPart, int sequence, long bidAskTime, int timeMillisSequence, long receivedBidAskTime)
    {
        var mapper = new QuoteMapper();

        // Native to managed: as received, bid and ask times in seconds.
        var native = new QuoteNative
        {
            TimeMillisSequence = timeMillisSequence,
            TimeNanoPart = nanoPart,
            BidTime = receivedBidAskTime,
            AskTime = receivedBidAskTime,
        };
        var received = (Quote)mapper.FromNative((EventTypeNative*)&native);
        Assert.Multiple(() =>
        {
            Assert.That(received.Time, Is.EqualTo(timeMs));
            Assert.That(received.TimeNanoPart, Is.EqualTo(nanoPart));
            Assert.That(received.Sequence, Is.EqualTo(sequence & 0x3FFFFF));
            Assert.That(received.BidTime, Is.EqualTo(receivedBidAskTime));
            Assert.That(received.AskTime, Is.EqualTo(receivedBidAskTime));
            Assert.That(received.TimeNanos, Is.EqualTo((timeMs * 1_000_000L) + nanoPart));
        });

        // Managed to native: as published.
        var quote = new Quote
        {
            BidTime = bidAskTime,
            AskTime = bidAskTime,
            Sequence = sequence & 0x3FFFFF,
            TimeNanoPart = nanoPart,
        };
        var ptr = (QuoteNative*)mapper.ToNative(quote);
        try
        {
            var published = *ptr;
            Assert.Multiple(() =>
            {
                Assert.That(published.TimeMillisSequence, Is.EqualTo(timeMillisSequence));
                Assert.That(published.TimeNanoPart, Is.EqualTo(nanoPart));
                Assert.That(published.BidTime, Is.EqualTo(bidAskTime));
                Assert.That(published.AskTime, Is.EqualTo(bidAskTime));
            });
        }
        finally
        {
            mapper.Release((EventTypeNative*)ptr);
        }
    }
}
