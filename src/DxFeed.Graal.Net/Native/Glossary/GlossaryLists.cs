// <copyright file="GlossaryLists.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Native.Glossary;

/// <summary>
/// <c>dxfg_v4_double_list</c>: a list of doubles stored inline.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DoubleListNative
{
    public int Size;
    public double* Elements;
}

/// <summary>
/// <c>dxfg_v4_string_to_double_map_entry_t</c>: a UTF-8 key and a double value.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct StringToDoubleMapEntryNative
{
    public nint Key;
    public double Value;
}

/// <summary>
/// <c>dxfg_v4_string_to_double_map_entry_list</c>: a list of map entries stored inline.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct StringToDoubleMapEntryListNative
{
    public int Size;
    public StringToDoubleMapEntryNative* Elements;
}
