// <copyright file="ExperimentalApi.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Utils;

/// <summary>
/// The arguments of the <c>System.Diagnostics.CodeAnalysis.ExperimentalAttribute</c> of the experimental public API.
/// A consumer opts in with <c>&lt;NoWarn&gt;$(NoWarn);DXFEED0001&lt;/NoWarn&gt;</c> or
/// <c>#pragma warning disable DXFEED0001</c>.
/// </summary>
internal static class ExperimentalApi
{
    /// <summary>
    /// The id of the diagnostic the compiler reports at each use of the experimental API.
    /// </summary>
    public const string DiagnosticId = "DXFEED0001";

    /// <summary>
    /// The documentation of the experimental API: the "Authentication" section of the README, which tells how to opt
    /// in.
    /// </summary>
    public const string UrlFormat = "https://github.com/dxFeed/dxfeed-graal-net-api#authentication";
}
