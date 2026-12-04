// <copyright file="MessageConnectorNativeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Endpoint;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Checks the layouts of the native connector structs and the mapping of native values, without an endpoint.
/// </summary>
[TestFixture]
public class MessageConnectorNativeTest
{
    [Test]
    public void TheStructsHaveTheLayoutsOfTheHeader()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Marshal.SizeOf<MessageConnectorStatsNative>(), Is.EqualTo(48));
            Assert.That(Marshal.SizeOf<MessageConnectorIoStatsNative>(), Is.EqualTo(96));
            Assert.That(Marshal.SizeOf<ConnectionErrorNative>(), Is.EqualTo(IntPtr.Size == 8 ? 48 : 40));
            Assert.That(Marshal.OffsetOf<ConnectionErrorNative>(nameof(ConnectionErrorNative.Category)).ToInt32(),
                Is.EqualTo(IntPtr.Size == 8 ? 16 : 12));
            Assert.That(Marshal.OffsetOf<ConnectionErrorNative>(nameof(ConnectionErrorNative.Count)).ToInt32(),
                Is.EqualTo(IntPtr.Size == 8 ? 40 : 32));
        });
    }

    [Test]
    public void EveryStatisticsValueLandsOnItsProperty()
    {
        var stats = MessageConnectorNative.ToStatistics(new MessageConnectorStatsNative
        {
            ReadBytes = 1,
            WrittenBytes = 2,
            ReadDataRecords = 3,
            WrittenDataRecords = 4,
            ActiveConnectionCount = 5,
            ClosedConnectionCount = 6,
        });

        Assert.That(
            new[]
            {
                stats.ReadBytes, stats.WrittenBytes, stats.ReadDataRecords, stats.WrittenDataRecords,
                stats.ActiveConnectionCount, stats.ClosedConnectionCount,
            },
            Is.EqualTo(new long[] { 1, 2, 3, 4, 5, 6 }));
    }

    [Test]
    public void TheTwelveIoStatisticsValuesKeepTheirOrder()
    {
        var native = new long[12];
        for (var i = 0; i < native.Length; ++i)
        {
            native[i] = i + 1;
        }

        var buffer = Marshal.AllocHGlobal(sizeof(long) * native.Length);
        MessageConnectorIoStatistics stats;
        try
        {
            Marshal.Copy(native, 0, buffer, native.Length);
            stats = MessageConnectorNative.ToIoStatistics(Marshal.PtrToStructure<MessageConnectorIoStatsNative>(buffer));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        Assert.That(
            new[]
            {
                stats.ReadDataRecords, stats.WrittenDataRecords, stats.ReadSubRecords, stats.WrittenSubRecords,
                stats.ReadBytes, stats.WrittenBytes, stats.ReadDataLagSumUs, stats.WrittenDataLagSumUs,
                stats.ReadRttSumUs, stats.WrittenRttSumUs, stats.ActiveConnectionCount, stats.ClosedConnectionCount,
            },
            Is.EqualTo(native));
    }

    [TestCase(0, MessageConnectorKind.ClientSocket)]
    [TestCase(1, MessageConnectorKind.ServerSocket)]
    [TestCase(2, MessageConnectorKind.Other)]
    [TestCase(7, MessageConnectorKind.Other)]
    [TestCase(-1, MessageConnectorKind.Other)]
    public void AKindMapsAndAnUnknownOneIsOther(int native, MessageConnectorKind expected) =>
        Assert.That(MessageConnectorNative.ToKind(native), Is.EqualTo(expected));

    [TestCase(0, MessageConnectorState.Connecting)]
    [TestCase(1, MessageConnectorState.Connected)]
    [TestCase(2, MessageConnectorState.Disconnected)]
    [TestCase(9, MessageConnectorState.Disconnected)]
    public void AStateMapsAndAnUnknownOneIsDisconnected(int native, MessageConnectorState expected) =>
        Assert.That(MessageConnectorNative.ToState(native), Is.EqualTo(expected));

    [TestCase(0, ConnectionErrorCategory.Other)]
    [TestCase(1, ConnectionErrorCategory.Dns)]
    [TestCase(2, ConnectionErrorCategory.ConnectFailed)]
    [TestCase(3, ConnectionErrorCategory.ReadTimeout)]
    [TestCase(4, ConnectionErrorCategory.HeartbeatTimeout)]
    [TestCase(5, ConnectionErrorCategory.ClosedByRemote)]
    [TestCase(6, ConnectionErrorCategory.Tls)]
    [TestCase(7, ConnectionErrorCategory.Io)]
    [TestCase(42, ConnectionErrorCategory.Other)]
    public void ACategoryMapsAndAnUnknownOneIsOther(int native, ConnectionErrorCategory expected) =>
        Assert.That(MessageConnectorNative.ToCategory(native), Is.EqualTo(expected));

    [Test]
    public void TheErrorTimeIsUtcWithMilliseconds() =>
        Assert.That(
            TimeUtil.ToDateTimeOffset(1767323045678),
            Is.EqualTo(new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero)));

    [Test]
    public void ATimeOutOfRangeIsClamped()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TimeUtil.ToDateTimeOffset(long.MaxValue).Year, Is.EqualTo(9999));
            Assert.That(TimeUtil.ToDateTimeOffset(long.MinValue).Year, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnErrorIsCopiedWithItsStrings()
    {
        var address = Utf8StringMarshaler.StringToCoTaskMemUTF8("127.0.0.1:1234");
        var className = Utf8StringMarshaler.StringToCoTaskMemUTF8("java.net.ConnectException");
        var message = Utf8StringMarshaler.StringToCoTaskMemUTF8("Connection refused: ü");
        try
        {
            var error = MessageConnectorNative.ToConnectionError(new ConnectionErrorNative
            {
                Time = 1767323045678,
                Address = address,
                Category = 2,
                Dropped = 1,
                ExceptionClassName = className,
                Message = message,
                Count = 3,
            });

            Assert.Multiple(() =>
            {
                Assert.That(error.Time, Is.EqualTo(new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero)));
                Assert.That(error.Address, Is.EqualTo("127.0.0.1:1234"));
                Assert.That(error.Category, Is.EqualTo(ConnectionErrorCategory.ConnectFailed));
                Assert.That(error.Dropped, Is.True);
                Assert.That(error.ExceptionClassName, Is.EqualTo("java.net.ConnectException"));
                Assert.That(error.Message, Is.EqualTo("Connection refused: ü"));
                Assert.That(error.Count, Is.EqualTo(3));
                Assert.That(error.ToString(), Does.Contain("ConnectFailed").And.Contain("2026-01-02T03:04:05.678Z"));
            });
        }
        finally
        {
            Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(address);
            Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(className);
            Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(message);
        }
    }

    [Test]
    public void AMissingClassNameOrMessageIsNull()
    {
        var error = MessageConnectorNative.ToConnectionError(new ConnectionErrorNative { Category = 4 });
        Assert.Multiple(() =>
        {
            Assert.That(error.ExceptionClassName, Is.Null);
            Assert.That(error.Message, Is.Null);
            Assert.That(error.Address, Is.Empty);
            Assert.That(error.Dropped, Is.False);
            Assert.That(error.Category, Is.EqualTo(ConnectionErrorCategory.HeartbeatTimeout));
        });
    }
}
