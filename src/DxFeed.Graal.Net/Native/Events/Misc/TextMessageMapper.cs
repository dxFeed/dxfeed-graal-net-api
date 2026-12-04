// <copyright file="TextMessageMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Misc;

namespace DxFeed.Graal.Net.Native.Events.Misc;

internal sealed class TextMessageMapper : EventTypeMapper<TextMessage, TextMessageNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((TextMessageNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((TextMessage)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((TextMessageNative*)nativeEventType, (TextMessage)eventType);

    public override unsafe void Release(EventTypeNative* eventType)
    {
        if (eventType == (EventTypeNative*)0)
        {
            return;
        }

        var textMessageNative = (TextMessageNative*)eventType;
        textMessageNative->Text.Release();
        ReleaseEventType(eventType);
    }

    protected override unsafe TextMessage Convert(TextMessageNative* eventType)
    {
        var textMessage = new TextMessage();
        Fill(eventType, textMessage);
        return textMessage;
    }

    protected override unsafe TextMessageNative* Convert(TextMessage eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            TimeSequence = eventType.TimeSequence,
            Text = eventType.Text,
        };
        return ptr;
    }

    private static unsafe TextMessage Fill(TextMessageNative* eventType, TextMessage textMessage)
    {
        AssignEventType((EventTypeNative*)eventType, textMessage);
        textMessage.TimeSequence = eventType->TimeSequence;
        textMessage.Text = eventType->Text;
        return textMessage;
    }
}
