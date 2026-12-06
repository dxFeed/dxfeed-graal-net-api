// <copyright file="DiagnoseSecrets.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Text;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// Hides the logins, user names, passwords and tokens in every line that the Diagnose tool prints or writes, as the
/// Diagnose tools of the C++, Go and Rust APIs do. A line is masked twice: by the values of the credentials of the
/// addresses and the properties of the run wherever they occur (<see cref="NetTestSecrets"/>), so that a value quoted
/// out of its place, or one with a blank or a quote in it, is hidden whole, then by the keys and the user information
/// that stand in it (<see cref="Redact"/>).
/// </summary>
public sealed class DiagnoseSecrets
{
    /// <summary>
    /// The text that stands for a credential.
    /// </summary>
    public const string Placeholder = NetTestSecrets.Placeholder;

    private static readonly string[] SecretNames = { "login", "user", "username", "auth", "authorization" };

    // Any key that ends so: "keyStorePassword", "authToken", "apiKey", "clientSecret".
    private static readonly string[] SecretSuffixes =
    {
        "password", "passwd", "pwd", "token", "secret", "credentials", "apikey",
    };

    // The ends of the codecs, the scheme and the key before the user information.
    private static readonly char[] UserInfoPrefixEnds = { '+', '/', '=' };

    private readonly NetTestSecrets _values;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiagnoseSecrets"/> class.
    /// </summary>
    /// <param name="addresses">The addresses of the run.</param>
    /// <param name="properties">The properties of the run.</param>
    public DiagnoseSecrets(
        IEnumerable<string> addresses,
        IEnumerable<KeyValuePair<string, string>>? properties = null) =>
        _values = new NetTestSecrets(addresses, properties);

    /// <summary>
    /// Masks a line of the output: every credential value of the run in it, then its keys and user information. The
    /// values go first: <see cref="Redact"/> ends a value that is not quoted at a blank or a quote, so it would leave
    /// the rest of such a value in the line.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <returns>The line with <see cref="Placeholder"/> for every credential.</returns>
    public string Mask(string text) =>
        Redact(_values.Mask(text));

    /// <summary>
    /// Hides the credentials that a text holds by its form: the value after <c>=</c> of a key <c>login</c>,
    /// <c>user</c>, <c>username</c>, <c>auth</c>, <c>authorization</c> or of a key that ends with <c>password</c>,
    /// <c>passwd</c>, <c>pwd</c>, <c>token</c>, <c>secret</c>, <c>credentials</c> or <c>apikey</c> (with any prefix
    /// before a dot or a <c>-D</c> prefix, any case, blanks around <c>=</c>; a quoted value up to its closing quote)
    /// becomes <c>***</c>, and <c>user:password@</c> before a host becomes <c>***@</c> (the password may have
    /// <c>:</c>, <c>/</c>, <c>+</c>, <c>=</c> and <c>@</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without the credentials.</returns>
    public static string Redact(string text)
    {
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '=')
            {
                // The key ends before the blanks in front of "=".
                var keyEnd = i;
                while (keyEnd > 0 && IsBlank(text[keyEnd - 1]))
                {
                    keyEnd--;
                }

                var keyStart = keyEnd;
                while (keyStart > 0 && IsKeyChar(text[keyStart - 1]))
                {
                    keyStart--;
                }

                if (keyStart < keyEnd && IsSecretKey(text.Substring(keyStart, keyEnd - keyStart)))
                {
                    result.Append('=');

                    // The blanks after "=" stay as they are; the value starts after them.
                    while (i + 1 < text.Length && IsBlank(text[i + 1]))
                    {
                        result.Append(text[++i]);
                    }

                    result.Append(Placeholder);
                    if (i + 1 < text.Length && IsQuote(text[i + 1]))
                    {
                        // A quoted value ends with the same quote (or with the text).
                        var closing = text.IndexOf(text[i + 1], i + 2);
                        i = closing < 0 ? text.Length - 1 : closing;
                    }
                    else
                    {
                        while (i + 1 < text.Length && !IsValueEnd(text[i + 1]))
                        {
                            i++;
                        }
                    }

                    continue;
                }
            }
            else if (c == '@')
            {
                // "user:password@host": the fragment back to a boundary, which the result holds as is, has a password.
                var fragmentStart = i;
                while (fragmentStart > 0 && !IsUserInfoBoundary(text[fragmentStart - 1]))
                {
                    fragmentStart--;
                }

                var fragment = text.Substring(fragmentStart, i - fragmentStart);
                var infoStart = FindUserInfoStart(fragment);
                if (infoStart >= 0)
                {
                    // The password may have "@" too: the user information ends with the last "@" before a boundary.
                    var lastAt = i;
                    for (var j = i + 1; j < text.Length && !IsUserInfoBoundary(text[j]); j++)
                    {
                        if (text[j] == '@')
                        {
                            lastAt = j;
                        }
                    }

                    result.Length -= fragment.Length - infoStart;
                    result.Append(Placeholder).Append('@');
                    i = lastAt;
                    continue;
                }
            }

            result.Append(c);
        }

        return result.ToString();
    }

    private static bool IsSecretKey(string key)
    {
        // A system property of the command line: "-Duser=..." is the key "user".
        if (key.Length > 2 && key.StartsWith("-D", StringComparison.Ordinal))
        {
            key = key.Substring(2);
        }

        // The last segment of a dotted key: "dxfeed.password" is a password too.
        var dot = key.LastIndexOf('.');
        if (dot >= 0)
        {
            key = key.Substring(dot + 1);
        }

        foreach (var name in SecretNames)
        {
            if (key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var suffix in SecretSuffixes)
        {
            if (key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBlank(char c) =>
        c is ' ' or '\t';

    private static bool IsKeyChar(char c) =>
        char.IsLetterOrDigit(c) || c is '.' or '_' or '-';

    private static bool IsQuote(char c) =>
        c is '"' or '\'';

    // The end of a value that is not quoted: the next property, the end of a property block, a space or a quote.
    private static bool IsValueEnd(char c) =>
        c is ',' or ']' || IsQuote(c) || char.IsWhiteSpace(c);

    // The characters that cannot be inside "user:password@": the text around an address. "=" is not one of them: a
    // password may have it ("dGVzdA=="), and "key=" before the user information is cut off by FindUserInfoStart.
    private static bool IsUserInfoBoundary(char c) =>
        c is '(' or ')' or ',' or '[' or ']' || IsQuote(c) || char.IsWhiteSpace(c);

    /// <summary>
    /// Returns the start of <c>user:password</c> in the fragment of text before <c>@</c>, or -1 when it has no
    /// password. The fragment may start with <c>key=</c>, a scheme (<c>wss://</c>, the first <c>://</c>) or codecs
    /// (<c>tls+</c>). The user name has no <c>:</c>, <c>/</c>, <c>+</c> and <c>=</c>; the password may have them.
    /// </summary>
    private static int FindUserInfoStart(string fragment)
    {
        var start = 0;

        // The first "://" ends the scheme: "//" elsewhere belongs to the password ("me:pa//ss").
        var scheme = fragment.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            start = scheme + 3;
        }

        var colon = fragment.IndexOf(':', start);
        if (colon < 0)
        {
            return -1;
        }

        var prefix = fragment.Substring(0, colon).LastIndexOfAny(UserInfoPrefixEnds);
        if (prefix >= 0 && prefix + 1 > start)
        {
            start = prefix + 1;
        }

        return start;
    }
}
