// <copyright file="DiagnoseTool.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CommandLine;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Tools.Attributes;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// The Diagnose tool: checks the way to the data of an address step by step and prints a report with a verdict, as the
/// Diagnose tools of the C++, Go and Rust APIs do.
/// </summary>
[ToolInfo(
    "Diagnose",
    ShortDescription = "Checks the way to the data of an address, step by step.",
    Description = "Checks the way to the data of the address and prints a verdict: the versions (API, Graal Native " +
                  "SDK, QD, platform), DNS and a TCP connect to each IP address of each host, the states of the " +
                  "endpoint with their times and the connection errors, the first events of each type, their flags, " +
                  "the number of events per type, the time of the last event per symbol and the receive time minus " +
                  "the event time.\n" +
                  "The verdict is DATA, PARTIAL DATA, CONNECTED, NO DATA, CANNOT CONNECT or CANNOT RESOLVE, with a " +
                  "hint. The exit code is 0 for DATA, 2 for PARTIAL DATA, 3 for CONNECTED, NO DATA, 4 for CANNOT " +
                  "CONNECT, 5 for CANNOT RESOLVE and 1 for an error; with --compare it is the worse of the two.\n" +
                  "Logins, user names, passwords and tokens are hidden in the output and in the report; an error is " +
                  "named by its type.",
    Usage = new[] { "Diagnose <address> <types> <symbols> [<options>]" },
    PostOptions = new[] { "Example: Diagnose demo.dxfeed.com:7300 Quote,Trade AAPL,IBM --report diagnose.txt" })]
public sealed class DiagnoseTool : AbstractTool<DiagnoseArgs>
{
    /// <summary>
    /// The exit code of a wrong argument or an error.
    /// </summary>
    public const int ErrorExitCode = 1;

    /// <inheritdoc/>
    public override void Run(ICollection<string> args)
    {
        // The help screen comes from the base class; a wrong argument is exit code 1.
        var parsed = DefaultParser.ParseArguments<DiagnoseArgs>(args);
        if (args.Count == 0 ||
            (parsed.Tag == ParserResultType.NotParsed && !parsed.Errors.IsHelp() && !parsed.Errors.IsVersion()))
        {
            Environment.ExitCode = ErrorExitCode;
        }

        base.Run(args);
    }

    /// <inheritdoc/>
    public override void Run(DiagnoseArgs args) =>
        Environment.ExitCode = Execute(args, Console.Out, Console.Error);

    /// <summary>
    /// Runs the diagnosis.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <param name="stdout">The output: the report.</param>
    /// <param name="stderr">The errors.</param>
    /// <returns>The exit code: 0 for data, 2 to 5 by the worst verdict, 1 for a wrong argument or an error.</returns>
    public static int Execute(DiagnoseArgs args, TextWriter stdout, TextWriter stderr)
    {
        var addresses = new List<string> { args.Address };
        if (args.Compare != null)
        {
            addresses.Add(args.Compare);
        }

        // The properties are parsed here, so that their credentials are hidden in any message after it.
        IReadOnlyDictionary<string, string> properties;
        try
        {
            properties = ParseProperties(args.Properties);
        }
        catch (ArgumentException)
        {
            var secrets = new DiagnoseSecrets(addresses);
            stderr.WriteLine(secrets.Mask("The properties must be comma-separated key=value pairs: " + args.Properties));
            return ErrorExitCode;
        }

        var masker = new DiagnoseSecrets(addresses, properties);
        void Error(string text) => stderr.WriteLine(masker.Mask(text));

        try
        {
            if (args.Duration is < 1 or > DiagnoseArgs.MaxDuration)
            {
                Error(string.Format(
                    CultureInfo.InvariantCulture,
                    "The duration must be a whole number of seconds from 1 to {0}: {1}",
                    DiagnoseArgs.MaxDuration,
                    args.Duration));
                return ErrorExitCode;
            }

            var types = ResolveTypes(args.Types ?? string.Empty, out var unknown);
            if (unknown.Count > 0)
            {
                Error("There are unknown event types: " + string.Join(", ", unknown) + "! List of available event " +
                      "types: " + string.Join(", ", DXEndpoint.GetEventTypes().Select(t => t.Name).OrderBy(n => n)));
                return ErrorExitCode;
            }

            if (types.Count == 0)
            {
                Error("The resulting list of types is empty!");
                return ErrorExitCode;
            }

            var symbols = ParseSymbols(args.Symbols ?? string.Empty).ToList();
            if (symbols.Count == 0)
            {
                Error("The resulting list of symbols is empty!");
                return ErrorExitCode;
            }

            SystemProperty.SetProperties(properties);

            var printer = new DiagnosePrinter(masker, stdout);
            printer.Line($"Diagnose {args.Address} {args.Types} {args.Symbols}");
            printer.Line(string.Format(CultureInfo.InvariantCulture, "Duration: {0} s per address", args.Duration));
            if (!string.IsNullOrWhiteSpace(args.Properties))
            {
                printer.Line("Properties: " + args.Properties);
            }

            printer.Line("dxFeed Graal .NET API: " + ApiVersion());
            printer.Line("Graal Native SDK: " + Safe(SdkVersion.Get));
            printer.Line("Platform: " + PlatformUtils.PlatformDiagInfo + ", .NET " + Environment.Version);

            var run = new DiagnoseRun(printer, types, symbols, properties, TimeSpan.FromSeconds(args.Duration));
            var results = new List<DiagnoseResult> { run.Address(args.Address) };
            if (args.Compare != null)
            {
                results.Add(run.Address(args.Compare));
                run.Comparison(results[0], results[1]);
            }

            printer.Line(string.Empty);
            printer.Line("=== QD");
            printer.Line("QD: " + Safe(() => BuildInfo.Get().QdVersion ?? "unknown"));

            var worst = results.Max(result => result.Verdict.Kind);
            var code = DiagnoseVerdict.ExitCode(worst);
            if (args.Report != null)
            {
                try
                {
                    File.WriteAllText(args.Report, printer.Report);
                    stdout.WriteLine(masker.Mask("The report is written to " + args.Report));
                }
                catch (Exception e)
                {
                    Error("The report is not written to " + args.Report + ": " + DiagnoseRun.ExceptionName(e));
                    code = ErrorExitCode;
                }
            }

            return code;
        }
        catch (Exception e)
        {
            // The message of an exception may quote the address or a property: only its type is printed.
            Error("Diagnose failed: " + DiagnoseRun.ExceptionName(e));
            return ErrorExitCode;
        }
    }

    /// <summary>
    /// Resolves the event types by their names (any case, "all" for all of them), sorted by name.
    /// </summary>
    private static List<Type> ResolveTypes(string names, out List<string> unknown)
    {
        unknown = new List<string>();
        var available = DXEndpoint.GetEventTypes().ToList();
        var result = new HashSet<Type>();
        var trimmed = names.Trim().Trim(',');
        if (trimmed.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            result.UnionWith(available);
        }
        else
        {
            foreach (var name in trimmed.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0))
            {
                var type = available.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (type == null)
                {
                    unknown.Add(name);
                }
                else
                {
                    result.Add(type);
                }
            }
        }

        return result.OrderBy(type => type.Name, StringComparer.Ordinal).ToList();
    }

    private static string ApiVersion() =>
        typeof(DXEndpoint).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(DXEndpoint).Assembly.GetName().Version?.ToString()
        ?? "unknown";

    private static string Safe(Func<string> value)
    {
        try
        {
            return value();
        }
        catch (Exception e)
        {
            return "unknown (" + DiagnoseRun.ExceptionName(e) + ")";
        }
    }
}
