// <copyright file="OnDemandNativeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.OnDemand;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks the layout of the native property value and the mapping of property names and values, without a service.
/// </summary>
[TestFixture]
public class OnDemandNativeTest
{
    [Test]
    public void TheValueStructHasTheLayoutOfTheHeader()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Marshal.SizeOf<OnDemandPropertyValueNative>(), Is.EqualTo(24));
            Assert.That(Offset(nameof(OnDemandPropertyValueNative.BooleanValue)), Is.EqualTo(4));
            Assert.That(Offset(nameof(OnDemandPropertyValueNative.DoubleValue)), Is.EqualTo(8));
            Assert.That(Offset(nameof(OnDemandPropertyValueNative.TimeValue)), Is.EqualTo(16));
        });
    }

    [TestCase("replaySupported", "IsReplaySupported")]
    [TestCase("replay", "IsReplay")]
    [TestCase("clear", "IsClear")]
    [TestCase("speed", "Speed")]
    [TestCase("time", "Time")]
    [TestCase("somethingNew", "somethingNew")]
    [TestCase(null, null)]
    public void JavaPropertyNamesMapToNetNames(string? javaName, string? netName) =>
        Assert.That(OnDemandPropertyChangeListenerHandle.ToPropertyName(javaName), Is.EqualTo(netName));

    [Test]
    public void EachKindGivesItsTypedValue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindBoolean, BooleanValue = 1 }), Is.True);
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindBoolean, BooleanValue = 0 }), Is.False);
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindDouble, DoubleValue = 2.5 }),
                Is.EqualTo(2.5));
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindTime, TimeValue = 1273175268000 }),
                Is.EqualTo(new DateTimeOffset(2010, 5, 6, 19, 47, 48, TimeSpan.Zero)));
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindNull }), Is.Null);
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindOther, DoubleValue = 1 }), Is.Null);
            Assert.That(ToValue(new() { Kind = 99, BooleanValue = 1 }), Is.Null);
        });
    }

    [Test]
    public void ATimeOutOfTheRangeOfDateTimeOffsetIsClamped()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindTime, TimeValue = long.MinValue }),
                Is.EqualTo(DateTimeOffset.MinValue));
            Assert.That(ToValue(new() { Kind = OnDemandPropertyValueNative.KindTime, TimeValue = long.MaxValue }),
                Is.EqualTo(new DateTimeOffset(DateTimeOffset.MaxValue.UtcDateTime.AddTicks(
                    -(DateTimeOffset.MaxValue.UtcTicks % TimeSpan.TicksPerMillisecond)))));
        });
    }

    private static object? ToValue(OnDemandPropertyValueNative value) =>
        OnDemandPropertyChangeListenerHandle.ToValue(value);

    private static int Offset(string field) =>
        Marshal.OffsetOf<OnDemandPropertyValueNative>(field).ToInt32();
}
