// <copyright file="DiagnoseAddress.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// A host and port of an address that the network probe checks, or the reason why the part is not probed.
/// </summary>
/// <param name="Part">The part of the address as written (with its properties), for the output.</param>
/// <param name="Host">The host; empty when the part is skipped.</param>
/// <param name="Port">The port; 0 when the part is skipped.</param>
/// <param name="Skipped">The reason why the probe skips the part; <c>null</c> when it is a host and port.</param>
public sealed record DiagnoseProbeTarget(string Part, string Host, int Port, string? Skipped);

/// <summary>
/// The hosts and ports of a QD address.
/// </summary>
public static class DiagnoseAddress
{
    private static readonly char[] NotInHost = { ':', '/' };

    /// <summary>
    /// Returns the hosts and ports of a QD address that the network probe checks. The address is split by the commas
    /// outside of <c>(...)</c> and <c>[...]</c>; a group <c>(a,b)</c> is split again; the property blocks
    /// <c>[...]</c>, the codecs before the last <c>+</c> (<c>tls+</c>, <c>ssl[...]+</c>, <c>gzip+</c>) and
    /// <c>user:password@</c> are dropped. A part that is not <c>host:port</c> (a server address <c>:7300</c>,
    /// <c>tape:</c>, <c>file:</c>, <c>dxlink:wss://...</c>, a range of ports, an IPv6 literal) is returned with the
    /// reason why it is skipped.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The targets, in the order of the address.</returns>
    public static IReadOnlyList<DiagnoseProbeTarget> Split(string address)
    {
        var targets = new List<DiagnoseProbeTarget>();
        foreach (var part in SplitTopLevel(address, ','))
        {
            AddPart(targets, part);
        }

        return targets;
    }

    // Splits the text by the separator outside of (...) and [...].
    private static List<string> SplitTopLevel(string text, char separator)
    {
        var result = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '(' or '[')
            {
                depth++;
            }
            else if (c is ')' or ']' && depth > 0)
            {
                depth--;
            }
            else if (c == separator && depth == 0)
            {
                result.Add(text.Substring(start, i - start));
                start = i + 1;
            }
        }

        result.Add(text.Substring(start));
        return result;
    }

    // The position of the last separator outside of (...) and [...], or -1.
    private static int FindLastTopLevel(string text, char separator)
    {
        var depth = 0;
        var found = -1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '(' or '[')
            {
                depth++;
            }
            else if (c is ')' or ']' && depth > 0)
            {
                depth--;
            }
            else if (c == separator && depth == 0)
            {
                found = i;
            }
        }

        return found;
    }

    // Adds the targets of one part of an address: a group "(a,b)[properties]" or a single address.
    private static void AddPart(List<DiagnoseProbeTarget> targets, string part)
    {
        var text = part.Trim();
        if (text.Length == 0)
        {
            return;
        }

        if (text[0] == '(')
        {
            var depth = 0;
            var close = -1;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] is '(' or '[')
                {
                    depth++;
                }
                else if (text[i] is ')' or ']' && depth > 0 && --depth == 0 && text[i] == ')')
                {
                    close = i;
                    break;
                }
            }

            if (close >= 0)
            {
                // The properties after the group belong to each of its addresses: the group is split again.
                foreach (var inner in SplitTopLevel(text.Substring(1, close - 1), ','))
                {
                    AddPart(targets, inner);
                }

                return;
            }
        }

        targets.Add(Target(text));
    }

    private static DiagnoseProbeTarget Target(string text)
    {
        DiagnoseProbeTarget Skip(string reason) => new(text, string.Empty, 0, reason);

        var builder = new StringBuilder(text.Length);
        var ipv6 = false;

        // The property blocks are dropped; a block without "=" is an IPv6 literal such as [::1].
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '[')
            {
                var close = text.IndexOf(']', i);
                if (close < 0)
                {
                    break;
                }

                if (text.IndexOf('=', i, close - i) < 0)
                {
                    ipv6 = true;
                }

                i = close;
                continue;
            }

            builder.Append(text[i]);
        }

        if (ipv6)
        {
            return Skip("an IPv6 literal is not probed");
        }

        var address = builder.ToString();
        if (address.Contains("://"))
        {
            return Skip("not a host:port socket address");
        }

        // The codecs before the last "+" (tls+, ssl+, gzip+) and the "user:password@" before the host are dropped.
        var plus = FindLastTopLevel(address, '+');
        if (plus >= 0)
        {
            address = address.Substring(plus + 1);
        }

        var at = address.LastIndexOf('@');
        if (at >= 0)
        {
            address = address.Substring(at + 1);
        }

        address = address.Trim();
        var colon = address.LastIndexOf(':');
        if (colon < 0)
        {
            return Skip("no port");
        }

        if (colon == 0)
        {
            return Skip("a server address (no host)");
        }

        var host = address.Substring(0, colon);
        var port = address.Substring(colon + 1);
        if (host.IndexOfAny(NotInHost) >= 0)
        {
            return Skip("not a host:port socket address");
        }

        if (port.Contains('-'))
        {
            return Skip("a range of ports");
        }

        if (port.Length is 0 or > 5 || !port.All(c => c is >= '0' and <= '9'))
        {
            return Skip("not a host:port socket address");
        }

        var value = int.Parse(port, NumberStyles.None, CultureInfo.InvariantCulture);
        return value is 0 or > 65535
            ? Skip("the port is out of range")
            : new DiagnoseProbeTarget(text, host, value, null);
    }
}
