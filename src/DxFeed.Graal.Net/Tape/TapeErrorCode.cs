// <copyright file="TapeErrorCode.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// The kind of an error of the tape writer (<see cref="TapeException.Code"/>). The values from 1 are the codes of the
/// Graal Native SDK (<c>DXFG_V4_TAPE_ERROR_</c>); another code that the library reports is cast to this type as it is.
/// </summary>
public enum TapeErrorCode
{
    /// <summary>
    /// The writer could not be opened (<see cref="TapeWriter.Open(string)"/>): a malformed address, an option or a
    /// value that the writer does not support, a file that cannot be created or no memory; the message tells which.
    /// It is not a code of the SDK.
    /// </summary>
    Open = -1,

    /// <summary>
    /// A call of the writer failed without a code of its error, or the error could not be read: the error is lost.
    /// It is not a code of the SDK.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// An argument is wrong: a record, a field or an index out of range, an unknown name, a field of another serial
    /// type, a value out of range or a string that the field cannot take.
    /// </summary>
    InvalidArgument = 1,

    /// <summary>
    /// The call cannot be made in the current state of the writer: no record open, a record already open, or a closed
    /// writer.
    /// </summary>
    InvalidState = 2,

    /// <summary>
    /// The file of the tape cannot be written; the message has the error of the system. It is sticky: every later
    /// call and <see cref="TapeWriter.Close"/> fail with it.
    /// </summary>
    Io = 3,

    /// <summary>
    /// The writer cannot allocate memory. For a text tape that the thread of the writer cannot format, it is sticky,
    /// as <see cref="Io"/>.
    /// </summary>
    OutOfMemory = 4,
}
