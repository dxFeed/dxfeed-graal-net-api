// <copyright file="OrderImbalanceMapperTest.cs" company="Devexperts LLC">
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
public class OrderImbalanceMapperTest
{
    // DXFG_EVENT_ORDER_IMBALANCE in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.OrderImbalance, Is.EqualTo(26));

    [Test]
    public unsafe void TheStructHasTheLayoutOfTheHeader()
    {
        // dxfg_order_imbalance_t on a 64-bit platform: clazz (4 and 4 of padding), event_symbol (8), event_time (8),
        // source_id (4 and 4 of padding), time_sequence (8), ref_price (8), paired_size (8), imbalance_size (8),
        // near_price (8), far_price (8), flags (4 and 4 of padding).
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        var native = new OrderImbalanceNative
        {
            SourceId = 0x0A0B0C0D, TimeSequence = 0x0102030405060708L, FarPrice = 2.5, Flags = 0x11223344,
        };
        var atOffset24 = *(int*)((byte*)&native + 24);
        var atOffset32 = *(long*)((byte*)&native + 32);
        var atOffset72 = *(double*)((byte*)&native + 72);
        var atOffset80 = *(int*)((byte*)&native + 80);
        var size = sizeof(OrderImbalanceNative);

        Assert.Multiple(() =>
        {
            Assert.That(size, Is.EqualTo(88));
            Assert.That(Marshal.SizeOf<OrderImbalanceNative>(), Is.EqualTo(88));
            Assert.That(atOffset24, Is.EqualTo(0x0A0B0C0D));
            Assert.That(atOffset32, Is.EqualTo(0x0102030405060708L));
            Assert.That(atOffset72, Is.EqualTo(2.5));
            Assert.That(atOffset80, Is.EqualTo(0x11223344));
        });
    }

    [Test]
    public unsafe void TheMapperKeepsEveryField()
    {
        var mapper = new OrderImbalanceMapper();
        var imbalance = new OrderImbalance("IBM")
        {
            EventTime = 1796040000000L, EventSource = OrderSource.ARCA, Time = 1796040001123L, Sequence = 9,
            RefPrice = 10.5, PairedSize = 100, ImbalanceSize = 20, NearPrice = 10.25, FarPrice = 10.75,
            ImbalanceSide = ImbalanceSide.NoImbalance, AuctionType = AuctionType.Other,
        };

        var native = mapper.ToNative(imbalance);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.OrderImbalance));
            var converted = (OrderImbalance)mapper.FromNative(native);
            var filled = (OrderImbalance)mapper.FillFromNative(native, new OrderImbalance());
            foreach (var result in new[] { converted, filled })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(result.EventSymbol, Is.EqualTo("IBM"));
                    Assert.That(result.EventTime, Is.EqualTo(imbalance.EventTime));
                    Assert.That(result.EventSource, Is.SameAs(OrderSource.ARCA));
                    Assert.That(result.TimeSequence, Is.EqualTo(imbalance.TimeSequence));
                    Assert.That(result.RefPrice, Is.EqualTo(imbalance.RefPrice));
                    Assert.That(result.PairedSize, Is.EqualTo(imbalance.PairedSize));
                    Assert.That(result.ImbalanceSize, Is.EqualTo(imbalance.ImbalanceSize));
                    Assert.That(result.NearPrice, Is.EqualTo(imbalance.NearPrice));
                    Assert.That(result.FarPrice, Is.EqualTo(imbalance.FarPrice));
                    Assert.That(result.ImbalanceSide, Is.EqualTo(ImbalanceSide.NoImbalance));
                    Assert.That(result.AuctionType, Is.EqualTo(AuctionType.Other));
                });
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }
}
