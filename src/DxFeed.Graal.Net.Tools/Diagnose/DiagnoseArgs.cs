// <copyright file="DiagnoseArgs.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using CommandLine;
using DxFeed.Graal.Net.Tools.Arguments;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// The arguments of the Diagnose tool.
/// </summary>
public class DiagnoseArgs : IAddressArgRequired, ITypesArgRequired, ISymbolsArgRequired, IPropertyArg
{
    /// <summary>
    /// The default time to collect the events of one address, in seconds.
    /// </summary>
    public const int DefaultDuration = 10;

    /// <summary>
    /// The greatest time to collect the events of one address, in seconds.
    /// </summary>
    public const int MaxDuration = 3600;

    /// <inheritdoc/>
    public string Address { get; set; } = null!;

    /// <inheritdoc/>
    public string? Types { get; set; }

    /// <inheritdoc/>
    public string? Symbols { get; set; }

    /// <summary>
    /// Gets or sets the second address, diagnosed after the first one and compared with it.
    /// </summary>
    [Option("compare", Required = false, MetaValue = "<address>", HelpText =
        "The second address: it is diagnosed after the first one (the run takes twice as long) and compared with it.")]
    public string? Compare { get; set; }

    /// <summary>
    /// Gets or sets the time to collect the events of one address, in seconds.
    /// </summary>
    [Option("duration", Required = false, Default = DefaultDuration, MetaValue = "<seconds>", HelpText =
        "The time to collect the events of one address, in seconds (from 1 to 3600).")]
    public int Duration { get; set; } = DefaultDuration;

    /// <summary>
    /// Gets or sets the file to write the report to.
    /// </summary>
    [Option("report", Required = false, MetaValue = "<file>", HelpText =
        "The file to write the report to: the same text as the output, the logins, passwords and tokens hidden.")]
    public string? Report { get; set; }

    /// <inheritdoc/>
    public string? Properties { get; set; }
}
