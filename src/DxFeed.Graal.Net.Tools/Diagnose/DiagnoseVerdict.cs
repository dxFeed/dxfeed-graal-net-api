// <copyright file="DiagnoseVerdict.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using System.Linq;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// The verdict of a run, from the best to the worst.
/// </summary>
public enum DiagnoseVerdictKind
{
    /// <summary>
    /// The events came for all types and symbols.
    /// </summary>
    Data,

    /// <summary>
    /// The events came for some of the types and symbols.
    /// </summary>
    PartialData,

    /// <summary>
    /// The endpoint connected, but no events came.
    /// </summary>
    ConnectedNoData,

    /// <summary>
    /// The endpoint did not connect.
    /// </summary>
    CannotConnect,

    /// <summary>
    /// The host name does not resolve.
    /// </summary>
    CannotResolve,
}

/// <summary>
/// What a run of one address found: the input of the verdict.
/// </summary>
public sealed class DiagnoseRunSummary
{
    /// <summary>
    /// The symbol that stands for any symbol.
    /// </summary>
    public const string Wildcard = "*";

    /// <summary>
    /// Gets the requested event types (their names).
    /// </summary>
    public IList<string> Types { get; init; } = new List<string>();

    /// <summary>
    /// Gets the requested symbols; <see cref="Wildcard"/> stands for any symbol.
    /// </summary>
    public IList<string> Symbols { get; init; } = new List<string>();

    /// <summary>
    /// Gets the pairs (event type, symbol) that received events.
    /// </summary>
    public ISet<(string Type, string Symbol)> Received { get; init; } = new HashSet<(string, string)>();

    /// <summary>
    /// Gets or sets a value indicating whether the endpoint was in the connected state during the run.
    /// </summary>
    public bool WasConnected { get; set; }

    /// <summary>
    /// Gets or sets the category of the last connection error of the endpoint; <c>null</c> when there was none.
    /// </summary>
    public ConnectionErrorCategory? LastErrorCategory { get; set; }

    /// <summary>
    /// Gets or sets the text of the last connection error of the endpoint, without its message.
    /// </summary>
    public string? LastErrorText { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the probe had host names and resolved none of them.
    /// </summary>
    public bool NoHostResolved { get; set; }
}

/// <summary>
/// The verdict over the summary of a run, with a hint and the pairs without events.
/// </summary>
public sealed class DiagnoseVerdict
{
    private DiagnoseVerdict(DiagnoseVerdictKind kind, string hint, IReadOnlyList<string> missing)
    {
        Kind = kind;
        Hint = hint;
        Missing = missing;
    }

    /// <summary>
    /// Gets the kind of the verdict.
    /// </summary>
    public DiagnoseVerdictKind Kind { get; }

    /// <summary>
    /// Gets or sets the hint: what to check next.
    /// </summary>
    public string Hint { get; set; }

    /// <summary>
    /// Gets the pairs <c>Type Symbol</c> without events (for <see cref="DiagnoseVerdictKind.PartialData"/>).
    /// </summary>
    public IReadOnlyList<string> Missing { get; }

    /// <summary>
    /// Returns the name of a verdict as the report prints it, such as <c>CONNECTED, NO DATA</c>.
    /// </summary>
    /// <param name="kind">The verdict.</param>
    /// <returns>The name.</returns>
    public static string Name(DiagnoseVerdictKind kind) =>
        kind switch
        {
            DiagnoseVerdictKind.Data => "DATA",
            DiagnoseVerdictKind.PartialData => "PARTIAL DATA",
            DiagnoseVerdictKind.ConnectedNoData => "CONNECTED, NO DATA",
            DiagnoseVerdictKind.CannotConnect => "CANNOT CONNECT",
            DiagnoseVerdictKind.CannotResolve => "CANNOT RESOLVE",
            _ => "UNKNOWN",
        };

    /// <summary>
    /// Returns the exit code of the tool for a verdict: 0 for data, 2 to 5 for the problems (1 is a wrong argument or
    /// an error).
    /// </summary>
    /// <param name="kind">The verdict.</param>
    /// <returns>The exit code.</returns>
    public static int ExitCode(DiagnoseVerdictKind kind) =>
        kind switch
        {
            DiagnoseVerdictKind.Data => 0,
            DiagnoseVerdictKind.PartialData => 2,
            DiagnoseVerdictKind.ConnectedNoData => 3,
            DiagnoseVerdictKind.CannotConnect => 4,
            DiagnoseVerdictKind.CannotResolve => 5,
            _ => 1,
        };

    /// <summary>
    /// Computes the verdict over the summary of a run.
    /// </summary>
    /// <param name="summary">The summary.</param>
    /// <returns>The verdict.</returns>
    public static DiagnoseVerdict Compute(DiagnoseRunSummary summary)
    {
        var missing = new List<string>();
        var present = 0;
        foreach (var type in summary.Types)
        {
            foreach (var symbol in summary.Symbols)
            {
                var hasData = symbol == DiagnoseRunSummary.Wildcard
                    ? summary.Received.Any(pair => pair.Type == type)
                    : summary.Received.Contains((type, symbol));
                if (hasData)
                {
                    present++;
                }
                else
                {
                    missing.Add(type + " " + symbol);
                }
            }
        }

        if (present > 0 && missing.Count == 0)
        {
            return new(DiagnoseVerdictKind.Data, string.Empty, missing);
        }

        if (present > 0)
        {
            return new(
                DiagnoseVerdictKind.PartialData,
                "No events for some symbols: check the spelling of the symbols and the entitlements for them; " +
                "a symbol that does not trade now is silent too.",
                missing);
        }

        var none = new List<string>();
        if (summary.WasConnected)
        {
            var hint = "The endpoint connected but no events came: likely not entitled or not in the endpoint filter; " +
                       "check the endpoint IPF. A symbol that does not trade now is silent too.";

            // A connection that broke after the login (a rejected login, a dropped link) is a likelier cause.
            if (summary.LastErrorText != null)
            {
                hint += " Last connection error: " + summary.LastErrorText;
            }

            return new(DiagnoseVerdictKind.ConnectedNoData, hint, none);
        }

        if (summary.LastErrorCategory == ConnectionErrorCategory.Dns)
        {
            return new(
                DiagnoseVerdictKind.CannotResolve,
                "The host name does not resolve: check the address and the DNS of this machine. Last error: " +
                summary.LastErrorText,
                none);
        }

        if (summary.LastErrorCategory == null && summary.NoHostResolved)
        {
            return new(
                DiagnoseVerdictKind.CannotResolve,
                "The host name does not resolve: check the address and the DNS of this machine.",
                none);
        }

        return new(
            DiagnoseVerdictKind.CannotConnect,
            summary.LastErrorText != null
                ? "Last connection error: " + summary.LastErrorText
                : "The endpoint did not connect and reported no connection error.",
            none);
    }
}
