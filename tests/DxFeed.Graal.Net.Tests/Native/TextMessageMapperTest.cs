// <copyright file="TextMessageMapperTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Misc;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Misc;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class TextMessageMapperTest
{
    // DXFG_EVENT_TEXT_MESSAGE in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.TextMessage, Is.EqualTo(20));

    [Test]
    public unsafe void ReleasingANullPointerDoesNothing() =>
        Assert.DoesNotThrow(() => new TextMessageMapper().Release((EventTypeNative*)0));

    [Test]
    public unsafe void TheStructHasTheLayoutOfTheHeader()
    {
        // dxfg_text_message_t on a 64-bit platform: clazz (4 and 4 of padding), event_symbol (8), event_time (8),
        // time_sequence (8), text (8). The fields of a record struct are compiler-generated, so the offset of
        // time_sequence is checked through memory and the one of text follows from the size.
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        const long Marker = 0x0102030405060708L;
        var native = new TextMessageNative { TimeSequence = Marker };
        var atOffset24 = *(long*)((byte*)&native + 24);
        var size = sizeof(TextMessageNative);

        Assert.Multiple(() =>
        {
            Assert.That(size, Is.EqualTo(40));
            Assert.That(Marshal.SizeOf<TextMessageNative>(), Is.EqualTo(40));
            Assert.That(atOffset24, Is.EqualTo(Marker));
        });
    }

    [TestCase("IBM", "hello")]
    [TestCase("IBM", "Saé😀")]
    [TestCase("IBM", "")]
    [TestCase(null, null)]
    public unsafe void TheMapperKeepsEveryField(string? symbol, string? text)
    {
        var mapper = new TextMessageMapper();
        var message = new TextMessage(symbol, 1796040001123L, text) { Sequence = 6, EventTime = 1796040000000L };

        var native = mapper.ToNative(message);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.TextMessage));
            var converted = (TextMessage)mapper.FromNative(native);
            var filled = (TextMessage)mapper.FillFromNative(native, new TextMessage());
            foreach (var result in new[] { converted, filled })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(result.EventSymbol, Is.EqualTo(symbol));
                    Assert.That(result.EventTime, Is.EqualTo(1796040000000L));
                    Assert.That(result.TimeSequence, Is.EqualTo(message.TimeSequence));
                    Assert.That(result.Text, Is.EqualTo(text));
                });
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }
}
