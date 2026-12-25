// <copyright file="TapeSerialType.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// The serial type of a field of a QD record (<c>SerialFieldType</c> of QD), which decides the setter of the field.
/// The value of each member is the identifier of QD (<c>SerialFieldType.getId()</c>); another identifier that the
/// library reports is cast to this type as it is.
/// </summary>
public enum TapeSerialType
{
    /// <summary>
    /// <c>UTF_CHAR</c>: a char, set with <see cref="TapeWriter.SetInt"/> (a code point) or
    /// <see cref="TapeWriter.SetString"/>.
    /// </summary>
    UtfChar = 2,

    /// <summary>
    /// <c>COMPACT_INT</c>: an int, set with <see cref="TapeWriter.SetInt"/>.
    /// </summary>
    CompactInt = 8,

    /// <summary>
    /// <c>UTF_CHAR_ARRAY</c>: a string or the null string, set with <see cref="TapeWriter.SetString"/>.
    /// </summary>
    UtfCharArray = 10,

    /// <summary>
    /// <c>DECIMAL</c>: the raw int of QD's <c>Decimal</c>, set with <see cref="TapeWriter.SetInt"/>, or from a double
    /// with <see cref="TapeWriter.SetDouble"/>.
    /// </summary>
    Decimal = 24,

    /// <summary>
    /// <c>SHORT_STRING</c>: up to 4 chars from U+0000 to U+00FF (U+0000 skipped), set with
    /// <see cref="TapeWriter.SetString"/>, or as the code of QD's <c>ShortString.encode</c> with
    /// <see cref="TapeWriter.SetInt"/>.
    /// </summary>
    ShortString = 40,

    /// <summary>
    /// <c>TIME_SECONDS</c>: seconds since the epoch, set with <see cref="TapeWriter.SetInt"/>.
    /// </summary>
    TimeSeconds = 56,

    /// <summary>
    /// <c>SEQUENCE</c>: a sequence, set with <see cref="TapeWriter.SetInt"/>.
    /// </summary>
    Sequence = 72,

    /// <summary>
    /// <c>DATE</c>: a day id, set with <see cref="TapeWriter.SetInt"/>.
    /// </summary>
    Date = 88,

    /// <summary>
    /// <c>LONG</c>: a long, set with <see cref="TapeWriter.SetLong"/>.
    /// </summary>
    Long = 104,

    /// <summary>
    /// <c>WIDE_DECIMAL</c>: the raw long of QD's <c>WideDecimal</c>, set with <see cref="TapeWriter.SetWideDecimal"/>,
    /// or from a double with <see cref="TapeWriter.SetDouble"/>.
    /// </summary>
    WideDecimal = 120,

    /// <summary>
    /// <c>TIME_MILLIS</c>: milliseconds since the epoch, set with <see cref="TapeWriter.SetLong"/>.
    /// </summary>
    TimeMillis = 152,

    /// <summary>
    /// <c>SERIAL_OBJECT</c>: a serialized Java object, the field of the records <c>Message</c> and
    /// <c>Configuration</c>. This API has no setter for it: the field stays the null object.
    /// </summary>
    SerialObject = 249,
}
