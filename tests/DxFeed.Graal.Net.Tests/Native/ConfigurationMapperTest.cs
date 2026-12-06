// <copyright file="ConfigurationMapperTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Misc;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Events.Misc;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Tests.Native;

[TestFixture]
public class ConfigurationMapperTest
{
    // DXFG_EVENT_CONFIGURATION in dxfg_event_clazz_t of Graal Native SDK 3.20.0.
    [Test]
    public void TheEventCodeIsTheOneOfTheHeader() =>
        Assert.That((int)EventCodeNative.Configuration, Is.EqualTo(10));

    [Test]
    public void TheMapperIsRegistered() =>
        Assert.That(EventMapper.GetEventMapperByEventCode(EventCodeNative.Configuration),
            Is.InstanceOf<ConfigurationMapper>());

    [Test]
    public unsafe void ReleasingANullPointerDoesNothing() =>
        Assert.DoesNotThrow(() => new ConfigurationMapper().Release((EventTypeNative*)0));

    [Test]
    public unsafe void TheStructHasTheLayoutOfTheHeader()
    {
        // dxfg_configuration_t on a 64-bit platform: clazz (4 and 4 of padding), event_symbol (8),
        // event_time (8), version (4 and 4 of padding), attachment (8).
        Assume.That(IntPtr.Size, Is.EqualTo(8), "The offsets are the ones of a 64-bit platform");
        const long Marker = 0x0102030405060708L;
        var native = new ConfigurationNative { Version = 0x0A0B0C0D, Attachment = new StringNative(unchecked((nint)Marker)) };
        var atOffset24 = *(int*)((byte*)&native + 24);
        var atOffset32 = *(long*)((byte*)&native + 32);
        var size = sizeof(ConfigurationNative);

        Assert.Multiple(() =>
        {
            Assert.That(size, Is.EqualTo(40));
            Assert.That(Marshal.SizeOf<ConfigurationNative>(), Is.EqualTo(40));
            Assert.That(atOffset24, Is.EqualTo(0x0A0B0C0D));
            Assert.That(atOffset32, Is.EqualTo(Marker));
        });
    }

    [TestCase("IBM", "config")]
    [TestCase("IBM", "Saé😀")]
    [TestCase("IBM", "")]
    [TestCase(null, null)]
    public unsafe void TheMapperKeepsEveryField(string? symbol, string? attachment)
    {
        var mapper = new ConfigurationMapper();
        var configuration = new Configuration(symbol, attachment, 7) { EventTime = 1796040000000L };

        var native = mapper.ToNative(configuration);
        try
        {
            Assert.That(native->EventCode, Is.EqualTo(EventCodeNative.Configuration));
            var converted = (Configuration)mapper.FromNative(native);
            var filled = (Configuration)mapper.FillFromNative(native, new Configuration());
            foreach (var result in new[] { converted, filled })
            {
                Assert.Multiple(() =>
                {
                    Assert.That(result.EventSymbol, Is.EqualTo(symbol));
                    Assert.That(result.EventTime, Is.EqualTo(1796040000000L));
                    Assert.That(result.Version, Is.EqualTo(7));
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
