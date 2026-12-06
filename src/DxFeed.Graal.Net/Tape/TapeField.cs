// <copyright file="TapeField.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// A field of a record of the scheme of the tape writer, such as <c>BidPrice</c> of <c>Quote</c>
/// (<see cref="TapeRecord.Fields"/>).
/// <para>
/// Its index is the number of the field in the scheme. The setters of a writer number the fields as
/// <see cref="TapeWriter.FindField"/> does: with <c>time=field</c> the fields <c>EventTime</c> and
/// <c>EventSequence</c> come first, so the field <c>i</c> of the scheme is the field <c>i + 2</c> of the writer.
/// </para>
/// </summary>
public sealed class TapeField
{
    internal TapeField(int index, string name, TapeSerialType serialType)
    {
        Index = index;
        Name = name;
        SerialType = serialType;
    }

    /// <summary>
    /// Gets the number of the field in the scheme, from 0.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Gets the name of the field, the one of the header of a text tape, such as <c>BidPrice</c>.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the serial type of the field, which decides its setter.
    /// </summary>
    public TapeSerialType SerialType { get; }

    /// <summary>
    /// Returns the name of the field.
    /// </summary>
    /// <returns>The name.</returns>
    public override string ToString() =>
        Name;
}
