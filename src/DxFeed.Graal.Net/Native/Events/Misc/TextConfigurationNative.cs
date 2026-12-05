// <copyright file="TextConfigurationNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Events.Misc;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Events.Misc;

/// <summary>
/// The structure contains all the fields required
/// to build an <see cref="TextConfiguration"/> (<c>dxfg_text_configuration_t</c>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct TextConfigurationNative(
    EventTypeNative EventType,
    long TimeSequence,
    int Version,
    StringNative Text);
