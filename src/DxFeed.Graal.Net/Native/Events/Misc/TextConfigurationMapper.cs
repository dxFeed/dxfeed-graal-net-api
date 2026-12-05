// <copyright file="TextConfigurationMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Misc;

namespace DxFeed.Graal.Net.Native.Events.Misc;

internal sealed class TextConfigurationMapper : EventTypeMapper<TextConfiguration, TextConfigurationNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((TextConfigurationNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((TextConfiguration)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((TextConfigurationNative*)nativeEventType, (TextConfiguration)eventType);

    public override unsafe void Release(EventTypeNative* eventType)
    {
        if (eventType == (EventTypeNative*)0)
        {
            return;
        }

        var native = (TextConfigurationNative*)eventType;
        native->Text.Release();
        ReleaseEventType(eventType);
    }

    protected override unsafe TextConfiguration Convert(TextConfigurationNative* eventType)
    {
        var configuration = new TextConfiguration();
        Fill(eventType, configuration);
        return configuration;
    }

    protected override unsafe TextConfigurationNative* Convert(TextConfiguration eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            TimeSequence = eventType.TimeSequence,
            Version = eventType.Version,
            Text = eventType.Text,
        };
        return ptr;
    }

    private static unsafe TextConfiguration Fill(TextConfigurationNative* eventType, TextConfiguration configuration)
    {
        AssignEventType((EventTypeNative*)eventType, configuration);
        configuration.TimeSequence = eventType->TimeSequence;
        configuration.Version = eventType->Version;
        configuration.Text = eventType->Text;
        return configuration;
    }
}
