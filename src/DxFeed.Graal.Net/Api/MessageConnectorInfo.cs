// <copyright file="MessageConnectorInfo.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// A snapshot of a message connector of an endpoint (<see cref="DXEndpoint.GetConnectors()"/>):
/// its name, kind and state, its addresses, its connections and statistics, and its last connection error.
/// <br/>
/// An endpoint connected with <see cref="DXEndpoint.Connect"/> has one message connector per address of the
/// address string, for example a client socket for <c>host:port</c> or a server socket for <c>:port</c>.
/// <br/>
/// The snapshot never changes: call <see cref="DXEndpoint.GetConnectors()"/> again for newer values.
/// The values of one snapshot are read one after another, not as one consistent set, so they may disagree a little,
/// for example a client socket may be <see cref="MessageConnectorState.Connected"/> with no current address yet.
/// </summary>
public sealed class MessageConnectorInfo
{
    internal MessageConnectorInfo(
        string name,
        MessageConnectorKind kind,
        string address,
        IReadOnlyList<string> currentAddresses,
        MessageConnectorState state,
        bool isActive,
        int connectionCount,
        long closedConnectionCount,
        MessageConnectorStatistics statistics,
        MessageConnectorIoStatistics? ioStatistics,
        ConnectionError? lastError)
    {
        Name = name;
        Kind = kind;
        Address = address;
        CurrentAddresses = currentAddresses;
        State = state;
        IsActive = isActive;
        ConnectionCount = connectionCount;
        ClosedConnectionCount = closedConnectionCount;
        Statistics = statistics;
        IoStatistics = ioStatistics;
        LastError = lastError;
    }

    /// <summary>
    /// Gets the name of the connector.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the kind of the connector.
    /// </summary>
    public MessageConnectorKind Kind { get; }

    /// <summary>
    /// Gets the address the connector was configured with, credentials masked.
    /// </summary>
    public string Address { get; }

    /// <summary>
    /// Gets the <c>host:port</c> addresses a client socket connector is connected to now, one per open connection
    /// (a striped connector has several). It is empty when the connector is not connected,
    /// and always empty for the other kinds of connectors.
    /// </summary>
    public IReadOnlyList<string> CurrentAddresses { get; }

    /// <summary>
    /// Gets the state of the connector.
    /// </summary>
    public MessageConnectorState State { get; }

    /// <summary>
    /// Gets a value indicating whether the connector is started (it connects or reconnects), as opposed to stopped.
    /// </summary>
    public bool IsActive { get; }

    /// <summary>
    /// Gets the number of the open connections: those of a client socket (more than one for a striped connector)
    /// or those that a server socket accepted.
    /// </summary>
    public int ConnectionCount { get; }

    /// <summary>
    /// Gets the number of the connections closed since the connector was created:
    /// it grows on each drop and on each reconnect.
    /// </summary>
    public long ClosedConnectionCount { get; }

    /// <summary>
    /// Gets the statistics of the connector.
    /// </summary>
    public MessageConnectorStatistics Statistics { get; }

    /// <summary>
    /// Gets the I/O statistics of the connector,
    /// or <c>null</c> when the native library does not support them (before Graal Native SDK 3.18.0).
    /// </summary>
    public MessageConnectorIoStatistics? IoStatistics { get; }

    /// <summary>
    /// Gets the last connection error of the connector: the newest failed connect or dropped connection.
    /// It is <c>null</c> when the connector has had no error,
    /// and also when the native library does not support connection errors.
    /// </summary>
    public ConnectionError? LastError { get; }

    /// <inheritdoc/>
    public override string ToString() =>
        "MessageConnectorInfo{" +
        "name = " + Name +
        ", kind = " + Kind +
        ", address = " + Address +
        ", currentAddresses = [" + string.Join(", ", CurrentAddresses) + "]" +
        ", state = " + State +
        ", active = " + (IsActive ? "true" : "false") +
        ", connectionCount = " + ConnectionCount +
        ", closedConnectionCount = " + ClosedConnectionCount +
        ", readBytes = " + Statistics.ReadBytes +
        ", writtenBytes = " + Statistics.WrittenBytes +
        ", readDataRecords = " + Statistics.ReadDataRecords +
        ", writtenDataRecords = " + Statistics.WrittenDataRecords +
        ", lastError = " + (LastError?.ToString() ?? "null") +
        "}";
}
