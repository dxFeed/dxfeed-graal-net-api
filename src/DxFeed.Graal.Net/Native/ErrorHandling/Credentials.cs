// <copyright file="Credentials.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Text;
using System.Text.RegularExpressions;

namespace DxFeed.Graal.Net.Native.ErrorHandling;

/// <summary>
/// Hides credentials in text: the messages, class names and stack traces that come from Java, the error messages of
/// the native code and, through <c>InternalsVisibleTo</c>, every line that the Tools print. It is the only masker of
/// credentials by their form in the library and the Tools.
/// </summary>
/// <remarks>
/// <para>
/// A value after <c>=</c> is masked when its key, any case, is <c>login</c>, <c>user</c>, <c>username</c>,
/// <c>auth</c> or <c>authorization</c>, or ends with <c>password</c>, <c>passwd</c>, <c>pwd</c>, <c>token</c>,
/// <c>secret</c>, <c>credentials</c> or <c>apikey</c>. The key is the last segment of a dotted key, without a
/// <c>-D</c> prefix, and <c>_</c> and <c>-</c> in it do not count: <c>-Ddxfeed.password</c>, <c>access_token</c>,
/// <c>X-Api-Key</c>. The blanks between <c>=</c> and the value are masked with it. A quoted value ends with its quote.
/// Other values end by where the key stands:
/// </para>
/// <list type="bullet">
/// <item>after <c>?</c> or <c>&amp;</c> (a query): at <c>&amp;</c>, <c>#</c>, a blank, a quote or the end of the
/// block around it;</item>
/// <item>in a block <c>[...]</c> or <c>(...)</c> that opens at most 4096 characters before the key: at its
/// <c>]</c> or <c>)</c>;</item>
/// <item>elsewhere: at a blank, a quote or <c>]</c>.</item>
/// </list>
/// <para>
/// A value never spans a line break, so the stack frames after it stay. Outside a query, <c>,</c> ends a value only
/// when a blank or the next <c>key=</c> follows it: in <c>[user=a,password=ab,cd]</c> the password is <c>ab,cd</c>.
/// </para>
/// <para>
/// The user information of an address is masked too: <c>scheme://user@</c> and <c>scheme://user:password@</c>
/// (the password may have <c>@ , ; &amp; ( ) ?</c>), and <c>user:password@host</c> without a scheme or after codecs
/// such as <c>tls+</c> or a key such as <c>address=</c> (the password may have <c>@ : / + =</c>).
/// </para>
/// <para>
/// The value of an HTTP header is masked in two forms: after <c>header value:</c>, as in the error of a Java HTTP client
/// that rejects a header, up to the first stack frame or the end of the text, since a rejected value may have line
/// breaks; and after <c>Authorization:</c> or <c>Proxy-Authorization:</c>, any case, up to the end of the line.
/// </para>
/// <para>
/// The rules include those of <c>com.devexperts.util.LogUtil.hideCredentials</c> and of the Diagnose tools of the
/// other dxFeed APIs.
/// </para>
/// </remarks>
internal static class Credentials
{
    /// <summary>
    /// The text that stands for a credential in the texts of the library.
    /// </summary>
    public const string Mask = "****";

    // How far back from a key a block "[" or "(" is looked for: a key farther in a block is read as one out of a block.
    private const int MaxBlockDistance = 4096;

    // The closer of a value out of a block: none.
    private const char NoCloser = '\0';

    private static readonly string[] SecretNames = { "login", "user", "username", "auth", "authorization" };

    // Any key that ends so: "keyStorePassword", "authToken", "apiKey", "clientSecret".
    private static readonly string[] SecretSuffixes =
    {
        "password", "passwd", "pwd", "token", "secret", "credentials", "apikey",
    };

    // The ends of the codecs, the scheme and the key before the user information.
    private static readonly char[] UserInfoPrefixEnds = { '+', '/', '=' };

    // "scheme://user:password@": the user information has no "/", "[", "]" or blank and ends with the last "@".
    private static readonly Regex SchemeUserInfo = new(
        @"(://)([^/\[\]\s]+)(@)",
        RegexOptions.CultureInvariant);

    // "Illegal character(s) in message header value: Bearer ...": the value is masked with its line breaks, up to the
    // first stack frame ("at a.b.C.d(C.java:1)" or "... 7 more") or the end of the text.
    private static readonly Regex RejectedHeaderValue = new(
        @"(header value:[ \t]*).*?(?=\r?\n[ \t]+(?:at [^\s()]+\([^()\r\n]*\)|\.\.\. [0-9]+ )|\z)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    // "Authorization: Basic ...", and "Proxy-Authorization:" by its end.
    private static readonly Regex AuthorizationHeader = new(
        @"(Authorization:[ \t]*)[^\s][^\r\n]*",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private enum Place
    {
        Free,
        Query,
        Bracket,
        Parenthesis,
    }

    /// <summary>
    /// Returns the text with every credential it holds replaced by <see cref="Mask"/>.
    /// </summary>
    /// <param name="text">The text, or <c>null</c>.</param>
    /// <returns>The text without credentials, or <c>null</c> for <c>null</c>.</returns>
    public static string? Hide(string? text) =>
        Hide(text, Mask);

    /// <summary>
    /// Returns the text with every credential it holds replaced by the given placeholder.
    /// </summary>
    /// <param name="text">The text, or <c>null</c>.</param>
    /// <param name="placeholder">The text that stands for a credential.</param>
    /// <returns>The text without credentials, or <c>null</c> for <c>null</c>.</returns>
    public static string? Hide(string? text, string placeholder)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        text = HideHeaderValues(text!, placeholder);
        return HideByForm(SchemeUserInfo.Replace(text, "$1" + placeholder + "$3"), placeholder);
    }

    private static string HideHeaderValues(string text, string placeholder)
    {
        text = RejectedHeaderValue.Replace(text, "$1" + placeholder);
        return AuthorizationHeader.Replace(text, "$1" + placeholder);
    }

    private static string HideByForm(string text, string placeholder)
    {
        var result = new StringBuilder(text.Length);

        // The run is the part of the result after the last boundary of the user information. It is read from the
        // result, not from the text: a value masked in it has another length. Its ":" are counted, so that a run
        // without user information is not read again for each of its "@" until it has another ":".
        var runStart = 0;
        var runColons = 0;
        var colonsWithoutUserInfo = -1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '=' && FindSecretKey(text, i, out var keyStart))
            {
                result.Append('=').Append(placeholder);
                i = FindValueEnd(text, i + 1, keyStart) - 1;
                continue;
            }

            if (c == '@' && runColons > 0 && runColons != colonsWithoutUserInfo)
            {
                // "user:password@host": the run before "@" has a password.
                var infoStart = FindUserInfoStart(result.ToString(runStart, result.Length - runStart));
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

                    result.Length = runStart + infoStart;
                    result.Append(placeholder).Append('@');
                    runColons = 0;
                    i = lastAt;
                    continue;
                }

                colonsWithoutUserInfo = runColons;
            }

            result.Append(c);
            if (IsUserInfoBoundary(c))
            {
                runStart = result.Length;
                runColons = 0;
                colonsWithoutUserInfo = -1;
            }
            else if (c == ':')
            {
                runColons++;
            }
        }

        return result.ToString();
    }

    // Whether the key before the "=" at the given index is the key of a credential; the key may have blanks after it.
    private static bool FindSecretKey(string text, int equals, out int keyStart)
    {
        var keyEnd = equals;
        while (keyEnd > 0 && IsBlank(text[keyEnd - 1]))
        {
            keyEnd--;
        }

        keyStart = keyEnd;
        while (keyStart > 0 && IsKeyChar(text[keyStart - 1]))
        {
            keyStart--;
        }

        return keyStart < keyEnd && IsSecretKey(text.Substring(keyStart, keyEnd - keyStart));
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

        // "access_token", "api-key" and "X-Api-Key" are "accesstoken", "apikey" and "xapikey".
        key = key.Replace("_", string.Empty).Replace("-", string.Empty);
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

    /// <summary>
    /// Returns the index after the value that starts at the given index, after a <c>=</c>, with the blanks before it.
    /// </summary>
    private static int FindValueEnd(string text, int start, int keyStart)
    {
        var i = start;
        while (i < text.Length && IsBlank(text[i]))
        {
            i++;
        }

        if (i < text.Length && IsQuote(text[i]))
        {
            // A quoted value ends with the same quote, or with the line when the quote is not closed.
            for (var j = i + 1; j < text.Length; j++)
            {
                if (text[j] == text[i])
                {
                    return j + 1;
                }

                if (text[j] is '\r' or '\n')
                {
                    return j;
                }
            }

            return text.Length;
        }

        var closer = FindCloser(text, keyStart);
        var place = PlaceOf(text, keyStart, closer);
        for (; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '\r' or '\n' || (closer != NoCloser && c == closer))
            {
                return i;
            }

            switch (place)
            {
                case Place.Query:
                    if (c is '&' or '#' || IsQuote(c) || char.IsWhiteSpace(c))
                    {
                        return i;
                    }

                    break;
                case Place.Free:
                    if (c is ']' || IsQuote(c) || char.IsWhiteSpace(c) || (c == ',' && EndsValue(text, i)))
                    {
                        return i;
                    }

                    break;
                default:
                    if (c == ',' && EndsValue(text, i))
                    {
                        return i;
                    }

                    break;
            }
        }

        return text.Length;
    }

    private static Place PlaceOf(string text, int keyStart, char closer)
    {
        var before = keyStart;
        while (before > 0 && IsBlank(text[before - 1]))
        {
            before--;
        }

        if (before > 0 && text[before - 1] is '?' or '&')
        {
            return Place.Query;
        }

        return closer switch
        {
            ']' => Place.Bracket,
            ')' => Place.Parenthesis,
            _ => Place.Free,
        };
    }

    // The closer of the innermost block "[...]" or "(...)" of the line that is still open before the key, or NUL.
    private static char FindCloser(string text, int keyStart)
    {
        var depth = 0;
        for (var i = keyStart - 1; i >= 0 && i >= keyStart - MaxBlockDistance; i--)
        {
            switch (text[i])
            {
                case '\r' or '\n':
                    return NoCloser;
                case ']' or ')':
                    depth++;
                    break;
                case '[' or '(' when depth > 0:
                    depth--;
                    break;
                case '[':
                    return ']';
                case '(':
                    return ')';
            }
        }

        return NoCloser;
    }

    // Whether the "," at the given index ends a value: a blank, a line break, another "," or the next "key=" follows.
    private static bool EndsValue(string text, int comma)
    {
        var i = comma + 1;
        if (i >= text.Length || char.IsWhiteSpace(text[i]) || text[i] is ',' or ']' or ')')
        {
            return true;
        }

        while (i < text.Length && IsKeyChar(text[i]))
        {
            i++;
        }

        while (i < text.Length && IsBlank(text[i]))
        {
            i++;
        }

        return i < text.Length && text[i] == '=';
    }

    private static bool IsBlank(char c) =>
        c is ' ' or '\t';

    private static bool IsKeyChar(char c) =>
        char.IsLetterOrDigit(c) || c is '.' or '_' or '-';

    private static bool IsQuote(char c) =>
        c is '"' or '\'';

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
