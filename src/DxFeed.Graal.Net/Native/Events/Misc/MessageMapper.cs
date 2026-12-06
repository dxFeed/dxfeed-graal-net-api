// <copyright file="MessageMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Misc;

namespace DxFeed.Graal.Net.Native.Events.Misc;

internal sealed class MessageMapper : EventTypeMapper<Message, MessageNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((MessageNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((Message)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((MessageNative*)nativeEventType, (Message)eventType);

    public override unsafe void Release(EventTypeNative* eventType)
    {
        if (eventType == (EventTypeNative*)0)
        {
            return;
        }

        var native = (MessageNative*)eventType;
        native->Attachment.Release();
        ReleaseEventType(eventType);
    }

    protected override unsafe Message Convert(MessageNative* eventType)
    {
        var message = new Message();
        Fill(eventType, message);
        return message;
    }

    protected override unsafe MessageNative* Convert(Message eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            Attachment = eventType.Attachment,
        };
        return ptr;
    }

    private static unsafe Message Fill(MessageNative* eventType, Message message)
    {
        AssignEventType((EventTypeNative*)eventType, message);
        message.Attachment = eventType->Attachment;
        return message;
    }
}
