// <copyright file="ConfigurationMapper.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Misc;

namespace DxFeed.Graal.Net.Native.Events.Misc;

internal sealed class ConfigurationMapper : EventTypeMapper<Configuration, ConfigurationNative>
{
    public override unsafe IEventType FromNative(EventTypeNative* eventType) =>
        Convert((ConfigurationNative*)eventType);

    public override unsafe EventTypeNative* ToNative(IEventType eventType) =>
        (EventTypeNative*)Convert((Configuration)eventType);

    public override unsafe IEventType FillFromNative(EventTypeNative* nativeEventType, IEventType eventType) =>
        Fill((ConfigurationNative*)nativeEventType, (Configuration)eventType);

    public override unsafe void Release(EventTypeNative* eventType)
    {
        if (eventType == (EventTypeNative*)0)
        {
            return;
        }

        var native = (ConfigurationNative*)eventType;
        native->Attachment.Release();
        ReleaseEventType(eventType);
    }

    protected override unsafe Configuration Convert(ConfigurationNative* eventType)
    {
        var configuration = new Configuration();
        Fill(eventType, configuration);
        return configuration;
    }

    protected override unsafe ConfigurationNative* Convert(Configuration eventType)
    {
        var ptr = AllocEventType();
        *ptr = new()
        {
            EventType = CreateEventType(eventType),
            Version = eventType.Version,
            Attachment = eventType.Attachment,
        };
        return ptr;
    }

    private static unsafe Configuration Fill(ConfigurationNative* eventType, Configuration configuration)
    {
        AssignEventType((EventTypeNative*)eventType, configuration);
        configuration.Version = eventType->Version;
        configuration.Attachment = eventType->Attachment;
        return configuration;
    }
}
