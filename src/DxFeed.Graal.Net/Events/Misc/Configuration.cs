// <copyright file="Configuration.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Events.Misc;

/// <summary>
/// Configuration event with application-specific attachment.
/// <br/>
/// A configuration is a lasting event: a subscriber gets the last one published for the symbol.
/// <h3>Properties</h3>
/// <list type="bullet">
/// <item><see cref="EventSymbol"/> - symbol of this event;</item>
/// <item><see cref="Version"/> - version;</item>
/// <item><see cref="Attachment"/> - attachment.</item>
/// </list>
/// <h3>Versioning</h3>
/// The <see cref="Version"/> field is used to track changes to the event data.
/// When the version field is enabled (by default), events with a lower version number than the last received
/// will be dropped. This is useful for conflating events, where only the latest version of an event is processed.
/// This is only true when transferring under a <b>TICKER</b> contract and the version field is enabled.
/// <h3>Attachment</h3>
/// In Java the attachment is an arbitrary serializable object. The native layer passes it as a string, so here
/// it is a string: an attachment of another type that a Java publisher sends is received as its string
/// representation, and the string attachment published from .NET is received in Java as a <c>String</c>.
/// A Java attachment that cannot be represented as a string (the native layer cannot deserialize it) arrives
/// as <c>null</c>.
/// For a text payload prefer <see cref="TextConfiguration"/>.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/misc/Configuration.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.Configuration)]
public class Configuration : ILastingEvent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Configuration"/> class with default values.
    /// </summary>
    public Configuration()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Configuration"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public Configuration(string? eventSymbol) =>
        EventSymbol = eventSymbol;

    /// <summary>
    /// Initializes a new instance of the <see cref="Configuration"/> class with the specified event symbol
    /// and attachment.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    /// <param name="attachment">The specified attachment.</param>
    public Configuration(string? eventSymbol, string? attachment)
    {
        EventSymbol = eventSymbol;
        Attachment = attachment;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Configuration"/> class with the specified event symbol,
    /// attachment and version.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    /// <param name="attachment">The specified attachment.</param>
    /// <param name="version">The specified version.</param>
    public Configuration(string? eventSymbol, string? attachment, int version)
    {
        EventSymbol = eventSymbol;
        Attachment = attachment;
        Version = version;
    }

    /// <inheritdoc/>
    public string? EventSymbol { get; set; }

    /// <inheritdoc/>
    public long EventTime { get; set; }

    /// <summary>
    /// Gets or sets the version of this event. A higher value indicates a more recent update.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// Gets or sets the attachment of this event, or <c>null</c> when there is no attachment.
    /// </summary>
    public string? Attachment { get; set; }

    /// <summary>
    /// Returns string representation of this configuration event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "Configuration{" + StringUtil.EncodeNullableString(EventSymbol) +
        ", eventTime=" + TimeFormat.Default.WithMillis().Format(EventTime) +
        ", version=" + Version.ToString(CultureInfo.InvariantCulture) +
        ", attachment=" + StringUtil.EncodeNullableString(Attachment) +
        "}";
}
