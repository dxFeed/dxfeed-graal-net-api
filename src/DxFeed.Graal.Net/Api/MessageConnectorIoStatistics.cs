// <copyright file="MessageConnectorIoStatistics.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The I/O statistics of a message connector (<see cref="MessageConnectorInfo.IoStatistics"/>):
/// the data and subscription records, the bytes, the lags and the round-trip times read and written,
/// the open and the closed connections.
/// <br/>
/// The counters cover all the connections of the connector since it was created and are never reset:
/// take the differences between two snapshots. Units: records, bytes, and microseconds for the lags
/// and the round-trip times.
/// <br/>
/// The lags and the round-trip times are sums over the records, not samples: divide a sum by the matching
/// record count for an average per record, for example <see cref="ReadDataLagSumUs"/> by
/// <see cref="ReadDataRecords"/>, and check that the record difference is not 0 first.
/// The round-trip time is 0 until the first heartbeats have gone both ways (about a second after the connect).
/// Each lag or round-trip time over about 537 s comes out wrong, so a sum may then even decrease.
/// <br/>
/// A stopped connector (<see cref="MessageConnectorState.Disconnected"/>) reads 0 for the ten I/O counters;
/// the connection counts stay. On iOS the ten I/O counters stay 0.
/// The bytes are those of the QTP messages and may differ from the socket bytes of
/// <see cref="MessageConnectorStatistics"/>, for example with TLS.
/// </summary>
public sealed class MessageConnectorIoStatistics
{
    internal MessageConnectorIoStatistics(
        long readDataRecords,
        long writtenDataRecords,
        long readSubRecords,
        long writtenSubRecords,
        long readBytes,
        long writtenBytes,
        long readDataLagSumUs,
        long writtenDataLagSumUs,
        long readRttSumUs,
        long writtenRttSumUs,
        long activeConnectionCount,
        long closedConnectionCount)
    {
        ReadDataRecords = readDataRecords;
        WrittenDataRecords = writtenDataRecords;
        ReadSubRecords = readSubRecords;
        WrittenSubRecords = writtenSubRecords;
        ReadBytes = readBytes;
        WrittenBytes = writtenBytes;
        ReadDataLagSumUs = readDataLagSumUs;
        WrittenDataLagSumUs = writtenDataLagSumUs;
        ReadRttSumUs = readRttSumUs;
        WrittenRttSumUs = writtenRttSumUs;
        ActiveConnectionCount = activeConnectionCount;
        ClosedConnectionCount = closedConnectionCount;
    }

    /// <summary>
    /// Gets the data records read: they grow only when data arrives.
    /// </summary>
    public long ReadDataRecords { get; }

    /// <summary>
    /// Gets the data records written.
    /// </summary>
    public long WrittenDataRecords { get; }

    /// <summary>
    /// Gets the subscription records read: those a publisher receives.
    /// </summary>
    public long ReadSubRecords { get; }

    /// <summary>
    /// Gets the subscription records written: those a feed sends.
    /// </summary>
    public long WrittenSubRecords { get; }

    /// <summary>
    /// Gets the bytes of the QTP messages read, heartbeats included.
    /// </summary>
    public long ReadBytes { get; }

    /// <summary>
    /// Gets the bytes of the QTP messages written, heartbeats included.
    /// </summary>
    public long WrittenBytes { get; }

    /// <summary>
    /// Gets the sum over the data records read of their lag, in microseconds.
    /// Divided by <see cref="ReadDataRecords"/>, it is the average lag of the data received: the lag that the peer
    /// reported plus the round-trip time of the connection. On a publisher it stays 0.
    /// </summary>
    public long ReadDataLagSumUs { get; }

    /// <summary>
    /// Gets the sum over the data records written of their lag, in microseconds.
    /// Divided by <see cref="WrittenDataRecords"/>, it is the average time a record spent in this process.
    /// The records that the application publishes itself count the composing time only.
    /// </summary>
    public long WrittenDataLagSumUs { get; }

    /// <summary>
    /// Gets the sum over the records read of the round-trip time of the connection, in microseconds.
    /// Divide it by the sum of <see cref="ReadDataRecords"/> and <see cref="ReadSubRecords"/>.
    /// </summary>
    public long ReadRttSumUs { get; }

    /// <summary>
    /// Gets the sum over the records written of the round-trip time of the connection, in microseconds.
    /// Divide it by the sum of <see cref="WrittenDataRecords"/> and <see cref="WrittenSubRecords"/>.
    /// </summary>
    public long WrittenRttSumUs { get; }

    /// <summary>
    /// Gets the open connections.
    /// </summary>
    public long ActiveConnectionCount { get; }

    /// <summary>
    /// Gets the connections closed since the connector was created.
    /// </summary>
    public long ClosedConnectionCount { get; }

    /// <inheritdoc/>
    public override string ToString() =>
        "MessageConnectorIoStatistics{" +
        "readDataRecords = " + ReadDataRecords +
        ", writtenDataRecords = " + WrittenDataRecords +
        ", readSubRecords = " + ReadSubRecords +
        ", writtenSubRecords = " + WrittenSubRecords +
        ", readBytes = " + ReadBytes +
        ", writtenBytes = " + WrittenBytes +
        ", readDataLagSumUs = " + ReadDataLagSumUs +
        ", writtenDataLagSumUs = " + WrittenDataLagSumUs +
        ", readRttSumUs = " + ReadRttSumUs +
        ", writtenRttSumUs = " + WrittenRttSumUs +
        ", activeConnectionCount = " + ActiveConnectionCount +
        ", closedConnectionCount = " + ClosedConnectionCount +
        "}";
}
