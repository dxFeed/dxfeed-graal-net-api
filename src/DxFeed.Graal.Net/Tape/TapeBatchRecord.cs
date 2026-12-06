// <copyright file="TapeBatchRecord.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;

namespace DxFeed.Graal.Net.Tape;

/// <summary>
/// A record of <see cref="TapeWriter.WriteBatch"/>: the arguments of <see cref="TapeWriter.BeginRecord"/> and the
/// values of the fields.
/// </summary>
public sealed class TapeBatchRecord
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TapeBatchRecord"/> class.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="symbol">The symbol.</param>
    /// <param name="values">The values of the fields 0 to <c>values.Count - 1</c> of the writer, numbered as
    /// <see cref="TapeWriter.FindField"/> numbers them, copied; the fields after them are not set. With
    /// <c>time=field</c> the first two are <c>EventTime</c> and <c>EventSequence</c>: when both are 0, they take the
    /// time of <paramref name="timeMillis"/>.</param>
    /// <param name="eventFlags">The event flags, as <see cref="TapeWriter.BeginRecord"/> takes them.</param>
    /// <param name="timeMillis">The time of the event in milliseconds since the epoch, 0 for none, as
    /// <see cref="TapeWriter.BeginRecord"/> takes it.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> or <paramref name="values"/> is
    /// <c>null</c>.</exception>
    public TapeBatchRecord(
        TapeRecord record,
        string symbol,
        IReadOnlyList<TapeValue> values,
        int eventFlags = 0,
        long timeMillis = 0)
    {
        Record = record;
        Symbol = symbol ?? throw new ArgumentNullException(nameof(symbol));

        // A copy: the batch reads the values twice, to size its buffers and to fill them.
        Values = values?.ToArray() ?? throw new ArgumentNullException(nameof(values));
        EventFlags = eventFlags;
        TimeMillis = timeMillis;
    }

    /// <summary>
    /// Gets the record.
    /// </summary>
    public TapeRecord Record { get; }

    /// <summary>
    /// Gets the symbol.
    /// </summary>
    public string Symbol { get; }

    /// <summary>
    /// Gets the values of the fields from 0, numbered as <see cref="TapeWriter.FindField"/> numbers them.
    /// </summary>
    public IReadOnlyList<TapeValue> Values { get; }

    /// <summary>
    /// Gets the event flags (<see cref="Events.EventFlags"/>).
    /// </summary>
    public int EventFlags { get; }

    /// <summary>
    /// Gets the time of the event in milliseconds since the epoch, 0 for none.
    /// </summary>
    public long TimeMillis { get; }
}
