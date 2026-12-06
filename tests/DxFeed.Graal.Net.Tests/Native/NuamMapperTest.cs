// <copyright file="NuamMapperTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Custom;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Custom;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Tests.Events.Custom;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class NuamMapperTest
{
    // DXFG_EVENT_NUAM_ORDER, DXFG_EVENT_NUAM_TIME_AND_SALE and DXFG_EVENT_NUAM_TRADE in dxfg_event_clazz_t
    // of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodesAreTheOnesOfTheHeader() =>
        Assert.Multiple(() =>
        {
            Assert.That((int)EventCodeNative.NuamOrder, Is.EqualTo(23));
            Assert.That((int)EventCodeNative.NuamTimeAndSale, Is.EqualTo(24));
            Assert.That((int)EventCodeNative.NuamTrade, Is.EqualTo(25));
        });

    [Test]
    public unsafe void TheNuamOrderStructHasTheLayoutOfTheHeader()
    {
        // dxfg_nuam_order_t on a 64-bit platform: dxfg_order_t (152), actor_id at 152, participant_id at 156,
        // submitter_id at 160, on_behalf_of_submitter_id at 164, client_order_id at 168, customer_account at 176,
        // customer_info at 184, exchange_info at 192, time_in_force_data at 200, trigger_order_book_id at 204,
        // trigger_price at 208, trigger_session_type at 216 (and 4 of padding), order_quantity at 224,
        // display_quantity at 232, refresh_quantity at 240, leaves_quantity at 248, matched_quantity at 256,
        // nuam_flags at 264 (and 4 of padding).
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        var native = new NuamOrderNative
        {
            ActorId = 0x01020304, OnBehalfOfSubmitterId = 0x05060708, ExchangeInfo = new StringNative(0x1234),
            TimeInForceData = 0x0A0B0C0D, TriggerPrice = 1.5, TriggerSessionType = 0x11223344,
            OrderQuantity = 2.5, MatchedQuantity = 3.5, NuamFlags = 0x55667788,
        };
        var p = (byte*)&native;

        Assert.Multiple(() =>
        {
            Assert.That(sizeof(NuamOrderNative), Is.EqualTo(272));
            Assert.That(*(int*)(p + 152), Is.EqualTo(0x01020304));
            Assert.That(*(int*)(p + 164), Is.EqualTo(0x05060708));
            Assert.That(*(nint*)(p + 192), Is.EqualTo((nint)0x1234));
            Assert.That(*(int*)(p + 200), Is.EqualTo(0x0A0B0C0D));
            Assert.That(*(double*)(p + 208), Is.EqualTo(1.5));
            Assert.That(*(int*)(p + 216), Is.EqualTo(0x11223344));
            Assert.That(*(double*)(p + 224), Is.EqualTo(2.5));
            Assert.That(*(double*)(p + 256), Is.EqualTo(3.5));
            Assert.That(*(int*)(p + 264), Is.EqualTo(0x55667788));
        });
    }

    [Test]
    public unsafe void TheNuamTimeAndSaleStructHasTheLayoutOfTheHeader()
    {
        // dxfg_nuam_time_and_sale_t on a 64-bit platform: dxfg_time_and_sale_t (120), match_id at 120.
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        var native = new NuamTimeAndSaleNative { MatchId = 0x0102030405060708L };
        native.TimeAndSale = native.TimeAndSale with { TradeId = 0x1122334455667788L };
        var p = (byte*)&native;

        Assert.Multiple(() =>
        {
            Assert.That(sizeof(NuamTimeAndSaleNative), Is.EqualTo(128));
            Assert.That(*(long*)(p + 112), Is.EqualTo(0x1122334455667788L));
            Assert.That(*(long*)(p + 120), Is.EqualTo(0x0102030405060708L));
        });
    }

    [Test]
    public unsafe void TheNuamTradeStructHasTheLayoutOfTheHeader()
    {
        // dxfg_nuam_trade_t on a 64-bit platform: dxfg_trade_t (104), trade_stat_time at 104,
        // last_significant_price at 112, last_price_for_all at 120, number_of_trades at 128 (and 4 of padding),
        // vwap at 136.
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        var native = new NuamTradeNative
        {
            TradeStatTime = 0x0102030405060708L, LastSignificantPrice = 1.5, LastPriceForAll = 2.5,
            NumberOfTrades = 0x0A0B0C0D, Vwap = 3.5,
        };
        var p = (byte*)&native;

        Assert.Multiple(() =>
        {
            Assert.That(sizeof(NuamTradeNative), Is.EqualTo(144));
            Assert.That(*(long*)(p + 104), Is.EqualTo(0x0102030405060708L));
            Assert.That(*(double*)(p + 112), Is.EqualTo(1.5));
            Assert.That(*(double*)(p + 120), Is.EqualTo(2.5));
            Assert.That(*(int*)(p + 128), Is.EqualTo(0x0A0B0C0D));
            Assert.That(*(double*)(p + 136), Is.EqualTo(3.5));
        });
    }

    [Test]
    public unsafe void TheNuamOrderMapperKeepsEveryField()
    {
        var mapper = new NuamOrderMapper();
        var order = NuamEvents.NewOrder();

        var native = mapper.ToNative(order);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.NuamOrder));
            var converted = (NuamOrder)mapper.FromNative(native);
            var filled = (NuamOrder)mapper.FillFromNative(native, new NuamOrder());
            foreach (var result in new[] { converted, filled })
            {
                NuamEvents.AssertSameOrder(result, order);
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }

    [Test]
    public unsafe void TheNuamOrderMapperReleasesNullStrings()
    {
        var mapper = new NuamOrderMapper();
        var native = mapper.ToNative(new NuamOrder("SQM") { EventSource = OrderSource.NUAM });
        try
        {
            var result = (NuamOrder)mapper.FromNative(native);
            Assert.Multiple(() =>
            {
                Assert.That(result.ClientOrderId, Is.Null);
                Assert.That(result.CustomerAccount, Is.Null);
                Assert.That(result.CustomerInfo, Is.Null);
                Assert.That(result.ExchangeInfo, Is.Null);
                Assert.That(result.MarketMaker, Is.Null);
            });
        }
        finally
        {
            mapper.Release(native);
        }
    }

    [Test]
    public unsafe void TheNuamTimeAndSaleMapperKeepsEveryField()
    {
        var mapper = new NuamTimeAndSaleMapper();
        var timeAndSale = NuamEvents.NewTimeAndSale();

        var native = mapper.ToNative(timeAndSale);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.NuamTimeAndSale));
            var converted = (NuamTimeAndSale)mapper.FromNative(native);
            var filled = (NuamTimeAndSale)mapper.FillFromNative(native, new NuamTimeAndSale());
            foreach (var result in new[] { converted, filled })
            {
                NuamEvents.AssertSameTimeAndSale(result, timeAndSale);
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }

    [Test]
    public unsafe void TheNuamTimeAndSaleMapperReleasesNullStrings()
    {
        var mapper = new NuamTimeAndSaleMapper();
        var native = mapper.ToNative(new NuamTimeAndSale("SQM") { MatchId = 1 });
        try
        {
            var result = (NuamTimeAndSale)mapper.FromNative(native);
            Assert.Multiple(() =>
            {
                Assert.That(result.ExchangeSaleConditions, Is.Null);
                Assert.That(result.Buyer, Is.Null);
                Assert.That(result.Seller, Is.Null);
                Assert.That(result.MatchId, Is.EqualTo(1));
            });
        }
        finally
        {
            mapper.Release(native);
        }
    }

    [Test]
    public unsafe void TheNuamTradeMapperKeepsEveryField()
    {
        var mapper = new NuamTradeMapper();
        var trade = NuamEvents.NewTrade();

        var native = mapper.ToNative(trade);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.NuamTrade));
            var converted = (NuamTrade)mapper.FromNative(native);
            var filled = (NuamTrade)mapper.FillFromNative(native, new NuamTrade());
            foreach (var result in new[] { converted, filled })
            {
                NuamEvents.AssertSameTrade(result, trade);
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }

    [Test]
    public unsafe void TheTimeAndSaleMapperStillKeepsEveryField()
    {
        var mapper = new DxFeed.Graal.Net.Native.Events.Market.TimeAndSaleMapper();
        var timeAndSale = new TimeAndSale("SQM")
        {
            EventTime = 1796040000000L, EventFlags = 2, Index = 0x0102030405060708L, TimeNanoPart = 123,
            ExchangeCode = 'X', Price = 10.5, Size = 100, BidPrice = 10.25, AskPrice = 10.75,
            ExchangeSaleConditions = "ESC", Flags = 0x00001234, Buyer = "buyer", Seller = "seller", TradeId = 42,
        };

        var native = mapper.ToNative(timeAndSale);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.TimeAndSale));
            var result = (TimeAndSale)mapper.FromNative(native);
            Assert.That(result.ToString(), Is.EqualTo(timeAndSale.ToString()));
        }
        finally
        {
            mapper.Release(native);
        }
    }
}
