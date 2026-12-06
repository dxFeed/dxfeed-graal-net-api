// <copyright file="TapeCloseOutcome.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// The outcome of <see cref="TapeWriter.Close"/> without an error.
/// </summary>
public enum TapeCloseOutcome
{
    /// <summary>
    /// The tape is written to its end.
    /// </summary>
    Written,

    /// <summary>
    /// A record was open: it is not written, the rest of the tape is.
    /// </summary>
    RecordDiscarded,
}
