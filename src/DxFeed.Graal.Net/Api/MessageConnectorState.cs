// <copyright file="MessageConnectorState.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// The state of a message connector of an endpoint (<see cref="MessageConnectorInfo.State"/>).
/// </summary>
public enum MessageConnectorState
{
    /// <summary>
    /// The connector is started and not connected yet, or reconnects after a failure or a drop.
    /// </summary>
    Connecting = 0,

    /// <summary>
    /// At least one connection of the connector is established.
    /// A server socket connector is connected once it listens on its port.
    /// </summary>
    Connected = 1,

    /// <summary>
    /// The connector is stopped, for example replaced by a connect to another address,
    /// or its endpoint is disconnected or closed.
    /// A state that a newer native library reports and this API does not know reads as this one too.
    /// </summary>
    Disconnected = 2,
}
