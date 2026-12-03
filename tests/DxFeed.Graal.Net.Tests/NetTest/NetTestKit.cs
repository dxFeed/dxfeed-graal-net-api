// <copyright file="NetTestKit.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Globalization;
using System.Text.Json;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Reads the conformance kit of the native SDK specification, copied next to the test assembly.
/// </summary>
internal static class NetTestKit
{
    /// <summary>
    /// The optional features that the NetTest tool declares; the kit entries are gated by them.
    /// </summary>
    public static readonly string[] Features = { "quote", "delivery", "isolate", "legacy" };

    public static string Directory =>
        Path.Combine(AppContext.BaseDirectory, "NetTest", "kit");

    public static string Text(string name) =>
        File.ReadAllText(Path.Combine(Directory, name));

    /// <summary>
    /// Reads a kit JSON file. The document is kept alive for the whole run, so elements can be passed around.
    /// </summary>
    public static JsonElement Json(string name) =>
        JsonElement.Parse(Text(name));

    public static ulong Hex(JsonElement element)
    {
        var text = element.GetString()!;
        return ulong.Parse(
            text.StartsWith("0x", StringComparison.Ordinal) ? text.Substring(2) : text,
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether a kit entry applies to this tool: every feature it requires is declared, every feature it requires
    /// to be absent (<c>!name</c>) is not.
    /// </summary>
    public static bool Applies(JsonElement entry)
    {
        if (!entry.TryGetProperty("requires", out var requires))
        {
            return true;
        }

        foreach (var item in requires.EnumerateArray())
        {
            var feature = item.GetString()!;
            var absent = feature.StartsWith('!');
            var declared = Features.Contains(absent ? feature.Substring(1) : feature);
            if (absent == declared)
            {
                return false;
            }
        }

        return true;
    }
}

#endif
