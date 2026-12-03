// <copyright file="NetTestSecrets.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The credentials of a run, kept out of everything the tool prints and writes. They are collected from the address
/// (the value of <c>login=</c> after its scheme, <c>password=</c>, <c>token=</c> and the other options whose name holds
/// <c>password</c>, <c>token</c> or <c>secret</c>, the password of <c>auth=&lt;user&gt;:&lt;password&gt;</c>, the
/// password of <c>user:password@</c> and such parameters of a URL query) and from the <c>-D</c> properties whose name
/// holds one of those words. An address is masked where its credentials stand; a free text, such as the message of an
/// exception, wherever one of the collected values occurs.
/// </summary>
public sealed class NetTestSecrets
{
    /// <summary>
    /// The text that stands for a credential.
    /// </summary>
    public const string Placeholder = "***";

    private static readonly string[] SecretWords = { "password", "token", "secret" };

    // The longest first, so that a value inside another one does not leave a part of the longer one.
    private readonly List<string> _values = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestSecrets"/> class.
    /// </summary>
    /// <param name="addresses">The addresses to take the credentials from.</param>
    /// <param name="properties">The system properties; those with a name of a credential are taken.</param>
    public NetTestSecrets(
        IEnumerable<string> addresses,
        IEnumerable<KeyValuePair<string, string>>? properties = null)
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (var address in addresses)
        {
            foreach (var (start, length) in Find(address))
            {
                values.Add(address.Substring(start, length));
            }
        }

        foreach (var property in properties ?? Array.Empty<KeyValuePair<string, string>>())
        {
            if (IsSecretName(property.Key) && property.Value.Length > 0)
            {
                values.Add(property.Value);
            }
        }

        _values.AddRange(values);
        _values.Sort((a, b) => b.Length != a.Length ? b.Length - a.Length : string.CompareOrdinal(a, b));
    }

    /// <summary>
    /// Gets the collected values, the longest first.
    /// </summary>
    public IReadOnlyList<string> Values =>
        _values;

    /// <summary>
    /// Gets the credentials of the settings of a run: those of its address and of its properties.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The credentials.</returns>
    public static NetTestSecrets Of(NetTestSettings settings) =>
        new(new[] { settings.Address }, settings.Properties);

    /// <summary>
    /// Gets the credentials of raw arguments, for a usage error that comes before the settings: every argument that is
    /// not an option is taken as an address, and every <c>-D&lt;key&gt;=&lt;value&gt;</c> as a property.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The credentials.</returns>
    public static NetTestSecrets OfArguments(IEnumerable<string> args)
    {
        var addresses = new List<string>();
        var properties = new List<KeyValuePair<string, string>>();
        foreach (var argument in args)
        {
            if (argument.StartsWith("-D", StringComparison.Ordinal))
            {
                var equals = argument.IndexOf('=');
                if (equals > 2)
                {
                    properties.Add(new(argument.Substring(2, equals - 2), argument.Substring(equals + 1)));
                }
            }
            else if (!argument.StartsWith('-'))
            {
                addresses.Add(argument);
            }
        }

        return new NetTestSecrets(addresses, properties);
    }

    /// <summary>
    /// Masks an address: its own credentials where they stand, then every collected value in it.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The address with <see cref="Placeholder"/> for every credential.</returns>
    public string MaskAddress(string address)
    {
        var spans = Find(address);
        if (spans.Count == 0)
        {
            return Mask(address);
        }

        spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        var text = new System.Text.StringBuilder(address.Length);
        var at = 0;
        foreach (var (start, length) in spans)
        {
            if (start < at)
            {
                continue;
            }

            text.Append(address, at, start - at).Append(Placeholder);
            at = start + length;
        }

        text.Append(address, at, address.Length - at);
        return Mask(text.ToString());
    }

    /// <summary>
    /// Masks a free text: replaces every occurrence of a collected value, as it is (ordinal), with
    /// <see cref="Placeholder"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The masked text.</returns>
    public string Mask(string text)
    {
        foreach (var value in _values)
        {
            // string.Replace(string, string) compares ordinally.
            text = text.Replace(value, Placeholder);
        }

        return text;
    }

    /// <summary>
    /// Finds the credentials in an address: the start and the length of every value to mask, none empty.
    /// </summary>
    private static List<(int Start, int Length)> Find(string address)
    {
        var spans = new List<(int Start, int Length)>();
        FindOptions(address, spans);
        FindUserInfoAndQuery(address, spans);
        spans.RemoveAll(span => span.Length <= 0);
        return spans;
    }

    /// <summary>
    /// The options in brackets: <c>[key=value,key=value]</c>, at any depth.
    /// </summary>
    private static void FindOptions(string address, List<(int Start, int Length)> spans)
    {
        var depth = 0;
        for (var i = 0; i < address.Length; i++)
        {
            var c = address[i];
            if (c == '[')
            {
                depth++;
            }
            else if (c == ']')
            {
                depth = Math.Max(0, depth - 1);
                continue;
            }
            else if (c != ',' || depth == 0)
            {
                continue;
            }

            // An option starts after the bracket or the comma.
            var key = i + 1;
            var equals = key;
            while (equals < address.Length && address[equals] is not ('=' or ',' or '[' or ']'))
            {
                equals++;
            }

            if (equals >= address.Length || address[equals] != '=')
            {
                continue;
            }

            var value = equals + 1;
            var end = value;
            while (end < address.Length && address[end] is not (',' or '[' or ']'))
            {
                end++;
            }

            AddValue(address.Substring(key, equals - key).Trim(), value, end, address, spans);
        }
    }

    /// <summary>
    /// The password of <c>user:password@</c> in every part of a multiple address, after the scheme of a URL if any,
    /// and the parameters of a URL query (<c>?token=...&amp;...</c>), outside the brackets of the options.
    /// </summary>
    private static void FindUserInfoAndQuery(string address, List<(int Start, int Length)> spans)
    {
        var depth = 0;
        var start = 0;
        for (var i = 0; i <= address.Length; i++)
        {
            var c = i < address.Length ? address[i] : '\0';
            if (c == '[')
            {
                depth++;
            }
            else if (c == ']')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (depth == 0 && (i == address.Length || c is '(' or ')' or ','))
            {
                FindInPart(address, start, i, spans);
                start = i + 1;
            }
        }
    }

    private static void FindInPart(string address, int start, int end, List<(int Start, int Length)> spans)
    {
        // The last '@' outside the brackets ends the user information.
        var depth = 0;
        var at = -1;
        var query = -1;
        for (var i = start; i < end; i++)
        {
            switch (address[i])
            {
                case '[':
                    depth++;
                    break;
                case ']':
                    depth = Math.Max(0, depth - 1);
                    break;
                case '@' when depth == 0:
                    at = i;
                    break;
                case '?' when depth == 0 && query < 0:
                    query = i;
                    break;
            }
        }

        if (at > start)
        {
            var scheme = address.LastIndexOf("://", at - 1, at - start, StringComparison.Ordinal);
            var user = scheme >= 0 ? scheme + 3 : start;
            var colon = address.IndexOf(':', user, at - user);
            if (colon >= 0)
            {
                spans.Add((colon + 1, at - colon - 1));
            }
        }

        if (query < 0 || query < at)
        {
            return;
        }

        var parameter = query + 1;
        while (parameter < end && address[parameter] != '[')
        {
            var stop = parameter;
            while (stop < end && address[stop] is not ('&' or '['))
            {
                stop++;
            }

            var equals = address.IndexOf('=', parameter, stop - parameter);
            if (equals > parameter)
            {
                AddValue(address.Substring(parameter, equals - parameter), equals + 1, stop, address, spans);
            }

            parameter = stop < end && address[stop] == '&' ? stop + 1 : stop;
        }
    }

    /// <summary>
    /// Adds the part of the value of an option or a parameter that is a credential.
    /// </summary>
    private static void AddValue(string key, int value, int end, string address, List<(int Start, int Length)> spans)
    {
        if (key.Equals("login", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("auth", StringComparison.OrdinalIgnoreCase))
        {
            // login=<scheme>:<value> keeps the scheme, auth=<user>:<password> the user.
            var colon = address.IndexOf(':', value, end - value);
            var from = colon >= 0 ? colon + 1 : value;
            spans.Add((from, end - from));
        }
        else if (IsSecretName(key))
        {
            spans.Add((value, end - value));
        }
    }

    private static bool IsSecretName(string name)
    {
        foreach (var word in SecretWords)
        {
            if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
