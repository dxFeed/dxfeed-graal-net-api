// <copyright file="Credentials.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Text.RegularExpressions;

namespace DxFeed.Graal.Net.Native.ErrorHandling;

/// <summary>
/// Hides credentials in text that comes from Java, such as exception messages and stack traces.
/// </summary>
/// <remarks>
/// The rules follow <c>com.devexperts.util.LogUtil.hideCredentials</c>: the user info of a URL
/// (<c>http://user:password@host</c> becomes <c>http://****@host</c>) and the values of
/// the <c>user</c>, <c>password</c>, <c>login</c> and <c>token</c> properties and query parameters
/// (<c>host:port[user=u,password=p]</c> becomes <c>host:port[user=****,password=****]</c>).
/// Java masks <c>user</c> and <c>password</c> only; <c>login</c> and <c>token</c> are masked here too.
/// Unlike Java, a property value ends at a line break, so the stack frames after it stay,
/// and the user info may contain <c>, ; &amp; ( ) ?</c>, so a password with them is masked whole.
/// </remarks>
internal static class Credentials
{
    private const string Mask = "****";

    private static readonly Regex Properties = new(
        @"([\[\(\?,;&]\s*(?:user|password|login|token)\s*=)([^\]\),;&\r\n]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex UserInfo = new(
        @"(://)([^/\[\]\s]+)(@)",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Returns the text with every credential it holds replaced by <c>****</c>.
    /// </summary>
    /// <param name="text">The text, or <c>null</c>.</param>
    /// <returns>The text without credentials, or <c>null</c> for <c>null</c>.</returns>
    public static string? Hide(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var result = Properties.Replace(text!, "$1" + Mask);
        return UserInfo.Replace(result, "$1" + Mask + "$3");
    }
}
