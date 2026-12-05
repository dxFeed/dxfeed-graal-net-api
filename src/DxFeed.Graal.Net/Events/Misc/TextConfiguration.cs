// <copyright file="TextConfiguration.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Events.Misc;

/// <summary>
/// Configuration event with text payload.
/// <br/>
/// A text configuration is a lasting event: a subscriber gets the last one published for the symbol.
/// When the version is enabled (the default), an event with a lower <see cref="Version"/> than the last received one
/// is dropped; this holds when the event is transferred under the ticker contract.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/misc/TextConfiguration.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.TextConfiguration)]
public class TextConfiguration : ILastingEvent
{
    /// <summary>
    /// Maximum allowed sequence value.
    /// <seealso cref="Sequence"/>
    /// </summary>
    public const int MaxSequence = (1 << 22) - 1;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextConfiguration"/> class.
    /// </summary>
    public TextConfiguration()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TextConfiguration"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public TextConfiguration(string? eventSymbol) =>
        EventSymbol = eventSymbol;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextConfiguration"/> class with the specified event symbol
    /// and text.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    /// <param name="text">The specified text.</param>
    public TextConfiguration(string? eventSymbol, string? text)
    {
        EventSymbol = eventSymbol;
        Text = text;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TextConfiguration"/> class with the specified event symbol, text
    /// and version.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    /// <param name="text">The specified text.</param>
    /// <param name="version">The specified version.</param>
    public TextConfiguration(string? eventSymbol, string? text, int version)
    {
        EventSymbol = eventSymbol;
        Text = text;
        Version = version;
    }

    /// <inheritdoc/>
    public string? EventSymbol { get; set; }

    /// <inheritdoc/>
    public long EventTime { get; set; }

    /// <summary>
    /// Gets or sets the time and the sequence of this configuration packed into one number: the time in seconds
    /// since the Unix epoch in the higher 32 bits, then the milliseconds part of the time (bits 22 to 31)
    /// and the <see cref="Sequence"/> (bits 0 to 21).
    /// <b>Do not set this value directly.</b>
    /// Change <see cref="Time"/> and/or <see cref="Sequence"/>.
    /// </summary>
    public long TimeSequence { get; set; }

    /// <summary>
    /// Gets or sets the time of this configuration.
    /// Time is measured in milliseconds between the current time and midnight, January 1, 1970 UTC.
    /// </summary>
    public long Time
    {
        get => ((TimeSequence >> 32) * 1000) + ((TimeSequence >> 22) & 0x3ff);
        set => TimeSequence = ((long)TimeUtil.GetSecondsFromTime(value) << 32) |
                              ((long)TimeUtil.GetMillisFromTime(value) << 22) | (uint)Sequence;
    }

    /// <summary>
    /// Gets or sets the sequence number of this configuration to distinguish the configurations that have the same
    /// <see cref="Time"/>. This sequence number does not have to be unique and does not need to be sequential.
    /// Sequence can range from 0 to <see cref="MaxSequence"/>.
    /// </summary>
    /// <exception cref="ArgumentException">If the sequence is out of range.</exception>
    public int Sequence
    {
        get => (int)TimeSequence & MaxSequence;
        set
        {
            if (value is < 0 or > MaxSequence)
            {
                throw new ArgumentException($"Sequence({value}) is < 0 or > MaxSequence({MaxSequence})", nameof(value));
            }

            TimeSequence = (TimeSequence & ~MaxSequence) | (uint)value;
        }
    }

    /// <summary>
    /// Gets or sets the version of this event. A higher value indicates a more recent update.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// Gets or sets the text of this configuration.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// Returns string representation of this text configuration.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "TextConfiguration{" + StringUtil.EncodeNullableString(EventSymbol) +
        ", eventTime=" + TimeFormat.Default.WithMillis().Format(EventTime) +
        ", time=" + TimeFormat.Default.WithMillis().Format(Time) +
        ", sequence=" + Sequence.ToString(CultureInfo.InvariantCulture) +
        ", version=" + Version.ToString(CultureInfo.InvariantCulture) +
        ", text='" + StringUtil.EncodeNullableString(Text) + "'" +
        "}";
}
