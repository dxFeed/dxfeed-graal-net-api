// <copyright file="NetTestWatchdog.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The timeouts are the settings of the watchdog and are read only by it.
#pragma warning disable SA1402

/// <summary>
/// The timeouts of the starvation watchdog.
/// </summary>
/// <param name="AfterRecord">With open connections, the time without records after the last record.</param>
/// <param name="AfterConnect">With open connections, the time without any record after the connection.</param>
public readonly record struct NetTestWatchdogTimeouts(TimeSpan AfterRecord, TimeSpan AfterConnect)
{
    /// <summary>
    /// The name of the environment variable that shortens the watchdog for tests of the tool:
    /// <c>&lt;after the last record, ms&gt;,&lt;after the connection, ms&gt;</c>. The usage does not document it.
    /// </summary>
    public const string VariableName = "DXFG_NETTEST_WATCHDOG";

    /// <summary>
    /// Gets the timeouts of the specification: 30 s after the last record, 60 s after the connection.
    /// </summary>
    public static NetTestWatchdogTimeouts Default =>
        new(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60));

    /// <summary>
    /// Reads the timeouts from the value of <see cref="VariableName"/>.
    /// </summary>
    /// <param name="value">The value; null or malformed gives <see cref="Default"/>.</param>
    /// <returns>The timeouts.</returns>
    public static NetTestWatchdogTimeouts FromVariable(string? value)
    {
        var parts = value?.Split(',');
        if (parts is { Length: 2 } &&
            long.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var record) &&
            long.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var connect))
        {
            return new NetTestWatchdogTimeouts(TimeSpan.FromMilliseconds(record), TimeSpan.FromMilliseconds(connect));
        }

        return Default;
    }
}

/// <summary>
/// The starvation watchdog: with open connections, no records for the timeout after the last record, or after the
/// connection when no record came at all. There is no verdict while nothing is connected, so a listening consumer
/// without a peer never starves and the clock starts only after a publisher was seen.
/// </summary>
public sealed class NetTestWatchdog
{
    private readonly NetTestWatchdogTimeouts _timeouts;
    private long? _connectedSince;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestWatchdog"/> class.
    /// </summary>
    /// <param name="timeouts">The timeouts.</param>
    public NetTestWatchdog(NetTestWatchdogTimeouts timeouts) =>
        _timeouts = timeouts;

    /// <summary>
    /// Checks the starvation.
    /// </summary>
    /// <param name="nowNanos">The monotonic time.</param>
    /// <param name="connections">The open connections of all instances.</param>
    /// <param name="lastRecordNanos">The monotonic time of the last record; 0 before the first one.</param>
    /// <returns>The text of the starvation, or null.</returns>
    public string? Check(long nowNanos, int connections, long lastRecordNanos)
    {
        if (connections <= 0)
        {
            _connectedSince = null;
            return null;
        }

        var connectedSince = _connectedSince ??= nowNanos;
        if (lastRecordNanos == 0)
        {
            var timeout = _timeouts.AfterConnect;
            return nowNanos - connectedSince >= timeout.Ticks * 100
                ? $"no records for {(long)timeout.TotalMilliseconds} ms after the connection, " +
                  $"with {connections} open connections"
                : null;
        }

        var afterRecord = _timeouts.AfterRecord;
        return nowNanos - Math.Max(lastRecordNanos, connectedSince) >= afterRecord.Ticks * 100
            ? $"no records for {(long)afterRecord.TotalMilliseconds} ms after the last record, " +
              $"with {connections} open connections"
            : null;
    }
}
