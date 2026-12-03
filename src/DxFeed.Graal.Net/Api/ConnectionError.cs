// <copyright file="ConnectionError.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// A connection error of a message connector: a failed connect or a dropped connection
/// (<see cref="MessageConnectorInfo.LastError"/>, <see cref="DXEndpoint.GetLastConnectionError()"/>).
/// <br/>
/// It is a copy: it does not change when the connector records a newer error.
/// A successful connection clears nothing: <see cref="Time"/> tells how old the error is.
/// </summary>
public sealed class ConnectionError
{
    internal ConnectionError(
        DateTimeOffset time,
        string address,
        ConnectionErrorCategory category,
        bool dropped,
        string? exceptionClassName,
        string? message,
        long count)
    {
        Time = time;
        Address = address;
        Category = category;
        Dropped = dropped;
        ExceptionClassName = exceptionClassName;
        Message = message;
        Count = count;
    }

    /// <summary>
    /// Gets the time of the error, in UTC with millisecond precision.
    /// </summary>
    public DateTimeOffset Time { get; }

    /// <summary>
    /// Gets the address the connector was configured with, credentials masked.
    /// For a multi-host address it is the whole list, not the host that failed.
    /// </summary>
    public string Address { get; }

    /// <summary>
    /// Gets the category of the error.
    /// </summary>
    public ConnectionErrorCategory Category { get; }

    /// <summary>
    /// Gets a value indicating whether an established connection was dropped (<c>true</c>)
    /// rather than a connect attempt failed (<c>false</c>).
    /// </summary>
    public bool Dropped { get; }

    /// <summary>
    /// Gets the class name of the Java exception, for example <c>java.net.ConnectException</c>,
    /// or <c>null</c> when there is none.
    /// </summary>
    public string? ExceptionClassName { get; }

    /// <summary>
    /// Gets the message of the exception, or of the log record when there is no exception,
    /// credentials masked, at most 256 characters; <c>null</c> when there is none.
    /// </summary>
    public string? Message { get; }

    /// <summary>
    /// Gets the number of errors of the connector up to this one, since the native library started to watch it.
    /// </summary>
    public long Count { get; }

    /// <inheritdoc/>
    public override string ToString() =>
        "ConnectionError{" +
        "time = " + Time.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) +
        ", address = " + Address +
        ", category = " + Category +
        ", dropped = " + (Dropped ? "true" : "false") +
        ", exceptionClassName = " + (ExceptionClassName ?? "null") +
        ", message = " + (Message ?? "null") +
        ", count = " + Count +
        "}";
}
