// <copyright file="MessageMapperTest.cs" company="Devexperts LLC">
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
public class MessageMapperTest
{
    // DXFG_EVENT_MESSAGE in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.Message, Is.EqualTo(11));

    [Test]
    public unsafe void ReleasingANullPointerDoesNothing() =>
        Assert.DoesNotThrow(() => new MessageMapper().Release((EventTypeNative*)0));

    [Test]
    public unsafe void TheStructHasTheLayoutOfTheHeader()
    {
        // dxfg_message_t on a 64-bit platform: clazz (4 and 4 of padding), event_symbol (8), event_time (8),
        // attachment (8). The fields of a record struct are compiler-generated, so the offset of attachment
        // is checked through memory.
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        var marker = unchecked((nint)0x0102030405060708L);
        var native = new MessageNative { Attachment = new(marker) };
        var atOffset24 = *(nint*)((byte*)&native + 24);
        var size = sizeof(MessageNative);

        Assert.Multiple(() =>
        {
            Assert.That(size, Is.EqualTo(32));
            Assert.That(Marshal.SizeOf<MessageNative>(), Is.EqualTo(32));
            Assert.That(atOffset24, Is.EqualTo(marker));
        });
    }

    [TestCase("IBM", "hello")]
    [TestCase("IBM", "Saé😀")]
    [TestCase("IBM", "")]
    [TestCase(null, null)]
    public unsafe void TheMapperKeepsEveryField(string? symbol, string? attachment)
    {
        var mapper = new MessageMapper();
        var message = new Message(symbol, attachment) { EventTime = 1796040000000L };

        var native = mapper.ToNative(message);
        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.Message));
                Assert.That(((MessageNative*)native)->Attachment.NativeStringPtr == 0, Is.EqualTo(attachment is null));
            });
            var converted = (Message)mapper.FromNative(native);
            var filled = (Message)mapper.FillFromNative(native, new Message());
            foreach (var result in new[] { converted, filled })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(result.EventSymbol, Is.EqualTo(symbol));
                    Assert.That(result.EventTime, Is.EqualTo(1796040000000L));
                    Assert.That(result.Attachment, Is.EqualTo(attachment));
                });
            }
        }
        finally
        {
            mapper.Release(native);
        }
    }
}
