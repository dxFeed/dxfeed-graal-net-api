// <copyright file="MessageConnectorKind.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The kind of a message connector of an endpoint (<see cref="MessageConnectorInfo.Kind"/>).
/// </summary>
public enum MessageConnectorKind
{
    /// <summary>
    /// A client socket connector: an address <c>host:port</c> that the endpoint connects to.
    /// </summary>
    ClientSocket = 0,

    /// <summary>
    /// A server socket connector: an address <c>:port</c> that the endpoint listens on.
    /// </summary>
    ServerSocket = 1,

    /// <summary>
    /// Any other connector (a file, a non-blocking or a custom connector),
    /// and a kind that a newer native library reports and this API does not know.
    /// </summary>
    Other = 2,
}
