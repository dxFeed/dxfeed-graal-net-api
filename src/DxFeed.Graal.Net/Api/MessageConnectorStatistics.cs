// <copyright file="MessageConnectorStatistics.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The statistics of a message connector (<see cref="MessageConnectorInfo.Statistics"/>):
/// the bytes and data records read and written, the open and the closed connections.
/// <br/>
/// The counters cover all the connections of the connector since it was created, the closed ones included,
/// and are never reset: take the differences between two snapshots.
/// A stopped connector (<see cref="MessageConnectorState.Disconnected"/>) reads 0 for the data records;
/// the bytes and the connection counts stay. On iOS the data records stay 0.
/// </summary>
public sealed class MessageConnectorStatistics
{
    internal MessageConnectorStatistics(
        long readBytes,
        long writtenBytes,
        long readDataRecords,
        long writtenDataRecords,
        long activeConnectionCount,
        long closedConnectionCount)
    {
        ReadBytes = readBytes;
        WrittenBytes = writtenBytes;
        ReadDataRecords = readDataRecords;
        WrittenDataRecords = writtenDataRecords;
        ActiveConnectionCount = activeConnectionCount;
        ClosedConnectionCount = closedConnectionCount;
    }

    /// <summary>
    /// Gets the bytes read, heartbeats included: they grow on an idle connection too.
    /// </summary>
    public long ReadBytes { get; }

    /// <summary>
    /// Gets the bytes written, heartbeats included.
    /// </summary>
    public long WrittenBytes { get; }

    /// <summary>
    /// Gets the data records read: they grow only when data arrives.
    /// </summary>
    public long ReadDataRecords { get; }

    /// <summary>
    /// Gets the data records written.
    /// </summary>
    public long WrittenDataRecords { get; }

    /// <summary>
    /// Gets the open connections. They count a new connection a moment after
    /// <see cref="MessageConnectorInfo.ConnectionCount"/> does, so right after a connect the two may differ.
    /// </summary>
    public long ActiveConnectionCount { get; }

    /// <summary>
    /// Gets the connections closed since the connector was created.
    /// </summary>
    public long ClosedConnectionCount { get; }

    /// <inheritdoc/>
    public override string ToString() =>
        "MessageConnectorStatistics{" +
        "readBytes = " + ReadBytes +
        ", writtenBytes = " + WrittenBytes +
        ", readDataRecords = " + ReadDataRecords +
        ", writtenDataRecords = " + WrittenDataRecords +
        ", activeConnectionCount = " + ActiveConnectionCount +
        ", closedConnectionCount = " + ClosedConnectionCount +
        "}";
}
