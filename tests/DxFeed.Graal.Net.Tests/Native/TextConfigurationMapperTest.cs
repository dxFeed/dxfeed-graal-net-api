// <copyright file="TextConfigurationMapperTest.cs" company="Devexperts LLC">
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
public class TextConfigurationMapperTest
{
    // DXFG_EVENT_TEXT_CONFIGURATION in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.TextConfiguration, Is.EqualTo(22));

    [Test]
    public unsafe void ReleasingANullPointerDoesNothing() =>
        Assert.DoesNotThrow(() => new TextConfigurationMapper().Release((EventTypeNative*)0));

    [Test]
    public unsafe void TheStructHasTheLayoutOfTheHeader()
    {
        // dxfg_text_configuration_t on a 64-bit platform: clazz (4 and 4 of padding), event_symbol (8),
        // event_time (8), time_sequence (8), version (4 and 4 of padding), text (8).
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        const long Marker = 0x0102030405060708L;
        var native = new TextConfigurationNative { TimeSequence = Marker, Version = 0x0A0B0C0D };
        var atOffset24 = *(long*)((byte*)&native + 24);
        var atOffset32 = *(int*)((byte*)&native + 32);
        var size = sizeof(TextConfigurationNative);

        Assert.Multiple(() =>
        {
            Assert.That(size, Is.EqualTo(48));
            Assert.That(Marshal.SizeOf<TextConfigurationNative>(), Is.EqualTo(48));
            Assert.That(atOffset24, Is.EqualTo(Marker));
            Assert.That(atOffset32, Is.EqualTo(0x0A0B0C0D));
        });
    }

    [TestCase("IBM", "config")]
    [TestCase("IBM", "Saé😀")]
    [TestCase("IBM", "")]
    [TestCase(null, null)]
    public unsafe void TheMapperKeepsEveryField(string? symbol, string? text)
    {
        var mapper = new TextConfigurationMapper();
        var configuration = new TextConfiguration(symbol, text, 7)
        {
            Time = 1796040001123L, Sequence = 6, EventTime = 1796040000000L,
        };

        var native = mapper.ToNative(configuration);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.TextConfiguration));
            var converted = (TextConfiguration)mapper.FromNative(native);
            var filled = (TextConfiguration)mapper.FillFromNative(native, new TextConfiguration());
            foreach (var result in new[] { converted, filled })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(result.EventSymbol, Is.EqualTo(symbol));
                    Assert.That(result.EventTime, Is.EqualTo(1796040000000L));
                    Assert.That(result.TimeSequence, Is.EqualTo(configuration.TimeSequence));
                    Assert.That(result.Version, Is.EqualTo(7));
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
