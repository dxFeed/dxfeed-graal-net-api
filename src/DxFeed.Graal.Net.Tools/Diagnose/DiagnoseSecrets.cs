// <copyright file="DiagnoseSecrets.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using DxFeed.Graal.Net.Native.ErrorHandling;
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
    /// Hides the credentials that a text holds by their form, with the rules of the library for the native error
    /// texts: the value after <c>=</c> of a key <c>login</c>, <c>user</c>, <c>username</c>, <c>auth</c>,
    /// <c>authorization</c> or of a key that ends with <c>password</c>, <c>passwd</c>, <c>pwd</c>, <c>token</c>,
    /// <c>secret</c>, <c>credentials</c> or <c>apikey</c> (with any prefix before a dot or a <c>-D</c> prefix, any
    /// case, blanks around <c>=</c>; a quoted value up to its closing quote) becomes <c>=***</c>, the user
    /// information before a host (<c>user:password@</c>, <c>scheme://user@</c>) becomes <c>***@</c>, and the value of
    /// an HTTP header after <c>header value:</c> or <c>Authorization:</c> becomes <c>***</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without the credentials.</returns>
    public static string Redact(string text) =>
        Credentials.Hide(text, Placeholder)!;
}
