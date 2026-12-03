// <copyright file="ConnectionErrorCategory.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The category of a connection error (<see cref="ConnectionError.Category"/>).
/// </summary>
public enum ConnectionErrorCategory
{
    /// <summary>
    /// None of the other categories, for example an error of the protocol or of the authentication,
    /// and a category that a newer native library reports and this API does not know.
    /// </summary>
    Other = 0,

    /// <summary>
    /// The host name of the address is not resolved (Java <c>java.net.UnknownHostException</c>).
    /// </summary>
    Dns = 1,

    /// <summary>
    /// The connect failed, was refused or timed out (Java <c>java.net.ConnectException</c>,
    /// <c>NoRouteToHostException</c>, <c>PortUnreachableException</c>).
    /// </summary>
    ConnectFailed = 2,

    /// <summary>
    /// A read of an established connection timed out (Java <c>java.net.SocketTimeoutException</c>).
    /// </summary>
    ReadTimeout = 3,

    /// <summary>
    /// The remote side sent no data and no heartbeat within the heartbeat timeout
    /// (the address option <c>[heartbeatTimeout=...]</c>), so the connection was closed. The error has no exception.
    /// </summary>
    HeartbeatTimeout = 4,

    /// <summary>
    /// The remote side closed the connection (Java <c>java.io.EOFException</c>).
    /// </summary>
    ClosedByRemote = 5,

    /// <summary>
    /// The TLS handshake or a TLS record failed, for example a <c>tls+</c> address of a port without TLS
    /// or a certificate that is not trusted (Java <c>javax.net.ssl.SSLException</c>).
    /// </summary>
    Tls = 6,

    /// <summary>
    /// Another I/O error, for example a connection reset (Java <c>java.io.IOException</c>).
    /// </summary>
    Io = 7,
}
