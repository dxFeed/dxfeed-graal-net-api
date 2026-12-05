// <copyright file="MarketMakerMapperTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Market;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class MarketMakerMapperTest
{
    // DXFG_EVENT_MARKET_MAKER in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.MarketMaker, Is.EqualTo(21));

    [Test]
    public unsafe void TheStructHasTheLayoutOfTheHeader()
    {
        // dxfg_market_maker_t on a 64-bit platform: clazz (4 and 4 of padding), event_symbol (8), event_time (8),
        // event_flags (4 and 4 of padding), index (8), bid_time (8), bid_price (8), bid_size (8), bid_count (8),
        // ask_time (8), ask_price (8), ask_size (8), ask_count (8).
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        var native = new MarketMakerNative { EventFlags = 0x0A0B0C0D, Index = 0x0102030405060708L, AskCount = 77 };
        var atOffset24 = *(int*)((byte*)&native + 24);
        var atOffset32 = *(long*)((byte*)&native + 32);
        var atOffset96 = *(long*)((byte*)&native + 96);

        Assert.Multiple(() =>
        {
            Assert.That(sizeof(MarketMakerNative), Is.EqualTo(104));
            Assert.That(Marshal.SizeOf<MarketMakerNative>(), Is.EqualTo(104));
            Assert.That(atOffset24, Is.EqualTo(0x0A0B0C0D));
            Assert.That(atOffset32, Is.EqualTo(0x0102030405060708L));
            Assert.That(atOffset96, Is.EqualTo(77));
        });
    }

    [Test]
    public unsafe void TheMapperKeepsEveryField()
    {
        var mapper = new MarketMakerMapper();
        var marketMaker = new MarketMaker("IBM")
        {
            EventTime = 1796040000000L, EventFlags = 0x4, ExchangeCode = 'Q', MarketMakerId = "NSDQ",
            BidTime = 1796040001000L, BidPrice = 10.5, BidSize = 100, BidCount = 3,
            AskTime = 1796040002000L, AskPrice = 10.75, AskSize = 200, AskCount = 4,
        };

        var native = mapper.ToNative(marketMaker);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.MarketMaker));
            var converted = (MarketMaker)mapper.FromNative(native);
            var filled = (MarketMaker)mapper.FillFromNative(native, new MarketMaker());
            foreach (var result in new[] { converted, filled })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(result.EventSymbol, Is.EqualTo("IBM"));
                    Assert.That(result.EventTime, Is.EqualTo(marketMaker.EventTime));
                    Assert.That(result.EventFlags, Is.EqualTo(marketMaker.EventFlags));
                    Assert.That(result.Index, Is.EqualTo(marketMaker.Index));
                    Assert.That(result.BidTime, Is.EqualTo(marketMaker.BidTime));
                    Assert.That(result.BidPrice, Is.EqualTo(marketMaker.BidPrice));
                    Assert.That(result.BidSize, Is.EqualTo(marketMaker.BidSize));
                    Assert.That(result.BidCount, Is.EqualTo(marketMaker.BidCount));
                    Assert.That(result.AskTime, Is.EqualTo(marketMaker.AskTime));
                    Assert.That(result.AskPrice, Is.EqualTo(marketMaker.AskPrice));
                    Assert.That(result.AskSize, Is.EqualTo(marketMaker.AskSize));
                    Assert.That(result.AskCount, Is.EqualTo(marketMaker.AskCount));
                });
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }
}
