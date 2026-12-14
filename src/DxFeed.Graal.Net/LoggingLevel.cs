// <copyright file="LoggingLevel.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net;

/// <summary>
/// The levels of the log, from the most verbose to none (see <see cref="Logging"/>).
/// The levels of the native library are those of <c>java.util.logging.Level</c>: <c>FINER</c> comes as
/// <see cref="Trace"/> and <c>CONFIG</c> as <see cref="Debug"/>.
/// </summary>
public enum LoggingLevel
{
    /// <summary>
    /// All messages (<c>Level.ALL</c>). Used to set a level, not as the level of a message.
    /// </summary>
    All = 0,

    /// <summary>
    /// The most detailed tracing messages (<c>Level.FINEST</c>, <c>Level.FINER</c>).
    /// </summary>
    Trace,

    /// <summary>
    /// The tracing and debug messages (<c>Level.FINE</c>, <c>Level.CONFIG</c>).
    /// </summary>
    Debug,

    /// <summary>
    /// The informational messages (<c>Level.INFO</c>).
    /// </summary>
    Info,

    /// <summary>
    /// The messages about a potential problem (<c>Level.WARNING</c>).
    /// </summary>
    Warn,

    /// <summary>
    /// The messages about a failure (<c>Level.SEVERE</c>).
    /// </summary>
    Error,

    /// <summary>
    /// No messages (<c>Level.OFF</c>). Used to set a level, not as the level of a message.
    /// </summary>
    Off,
}
