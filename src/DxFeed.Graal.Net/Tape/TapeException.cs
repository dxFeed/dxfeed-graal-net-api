// <copyright file="TapeException.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// An error of the tape writer: its kind and the message of the Graal Native SDK, with the credentials that it quotes
/// replaced by <c>****</c>, and for <see cref="TapeWriter.WriteBatch"/> the outcome of each record.
/// </summary>
public sealed class TapeException : Exception
{
    private static readonly TapeErrorCode?[] NoRecordErrors = Array.Empty<TapeErrorCode?>();

    /// <summary>
    /// Initializes a new instance of the <see cref="TapeException"/> class.
    /// </summary>
    /// <param name="code">The kind of the error.</param>
    /// <param name="message">The message of the error.</param>
    public TapeException(TapeErrorCode code, string message)
        : this(code, message, NoRecordErrors)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TapeException"/> class with the outcome of each record of a batch.
    /// </summary>
    /// <param name="code">The kind of the error.</param>
    /// <param name="message">The message of the error.</param>
    /// <param name="recordErrors">The outcome of each record: <c>null</c> for a record that was written.</param>
    internal TapeException(TapeErrorCode code, string message, IReadOnlyList<TapeErrorCode?> recordErrors)
        : base(message)
    {
        Code = code;
        RecordErrors = recordErrors;
    }

    /// <summary>
    /// Gets the kind of the error.
    /// </summary>
    public TapeErrorCode Code { get; }

    /// <summary>
    /// Gets, for an error of <see cref="TapeWriter.WriteBatch"/>, the outcome of each of its records: <c>null</c> for
    /// a record that was written, else the kind of its error. It is empty for the other calls.
    /// <para>
    /// An error of the file may come only when the batch is ended, after every record: then each record has
    /// <c>null</c> and the error is the one of the call.
    /// </para>
    /// </summary>
    public IReadOnlyList<TapeErrorCode?> RecordErrors { get; }
}
