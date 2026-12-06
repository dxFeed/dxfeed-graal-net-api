// <copyright file="MessageNative.cs" company="Devexperts LLC">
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
/// to build an <see cref="Message"/> (<c>dxfg_message_t</c>).
/// The attachment is declared as <c>void *</c> in the header and holds a UTF-8 string or <c>NULL</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal record struct MessageNative(
    EventTypeNative EventType,
    StringNative Attachment);
