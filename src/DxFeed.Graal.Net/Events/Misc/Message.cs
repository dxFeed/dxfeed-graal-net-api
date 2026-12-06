// <copyright file="Message.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Events.Misc;

/// <summary>
/// Message event with application-specific attachment. Messages are never conflated and are delivered to
/// all connected subscribers. There is no built-in persistence for messages. They are lost when subscribers
/// are not connected to the message publisher, so they shall be only used for notification purposes in
/// addition to persistence mechanism.
/// <br/>
/// The attachment is a string in this API: an attachment of another type published from Java is received as its
/// string representation, so it loses its type if the event is published again; an attachment that the native
/// library cannot deserialize is received as no attachment (<c>null</c>). For a text payload that passes
/// unchanged between all the APIs, prefer <see cref="TextMessage"/>.
/// <br/>
/// For more details see
/// <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/event/misc/Message.html">Javadoc</a>.
/// </summary>
[EventCode(EventCodeNative.Message)]
public class Message : IEventType
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Message"/> class.
    /// </summary>
    public Message()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Message"/> class with the specified event symbol.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    public Message(string? eventSymbol) =>
        EventSymbol = eventSymbol;

    /// <summary>
    /// Initializes a new instance of the <see cref="Message"/> class with the specified event symbol
    /// and attachment.
    /// </summary>
    /// <param name="eventSymbol">The specified event symbol.</param>
    /// <param name="attachment">The specified attachment.</param>
    public Message(string? eventSymbol, string? attachment)
    {
        EventSymbol = eventSymbol;
        Attachment = attachment;
    }

    /// <inheritdoc/>
    public string? EventSymbol { get; set; }

    /// <inheritdoc/>
    public long EventTime { get; set; }

    /// <summary>
    /// Gets or sets the attachment of this message, or <c>null</c> if there is no attachment.
    /// </summary>
    public string? Attachment { get; set; }

    /// <summary>
    /// Returns string representation of this message event.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "Message{" + StringUtil.EncodeNullableString(EventSymbol) +
        ", eventTime=" + TimeFormat.Default.WithMillis().Format(EventTime) +
        ", attachment=" + StringUtil.EncodeNullableString(Attachment) +
        "}";
}
