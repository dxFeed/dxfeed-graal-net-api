// <copyright file="NetTestTool.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using DxFeed.Graal.Net.Tools.Attributes;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The NetTest tool (specification <c>nettest/1</c>): publishes or receives generated market events at a controlled
/// rate and reports the rate and the lag.
/// </summary>
/// <remarks>
/// The tool has its own command-line parser and exit codes, so <c>Program.Main</c> runs it through
/// <see cref="Execute"/> before it touches the isolate. This class only carries the <see cref="ToolInfoAttribute"/>
/// that lists the tool next to the others.
/// </remarks>
[ToolInfo(
    "NetTest",
    ShortDescription = "Publishes or receives generated events and reports the rate and the lag.",
    Description = """
    The benchmark of the API: publishes (p) or receives (c) generated market events at a controlled rate and reports
    the rate and the end-to-end lag, as the NetTest tools of the other dxFeed APIs do (specification nettest/1).
    """,
    Usage = new[] { NetTestHelp.Synopsis })]
public sealed class NetTestTool : AbstractTool
{
    /// <summary>
    /// The name of the tool on the command line.
    /// </summary>
    public const string Name = NetTestParser.ToolName;

    /// <summary>
    /// Parses the arguments after the tool name and runs the tool. It creates no isolate for the help text and for
    /// a usage error.
    /// </summary>
    /// <param name="args">The arguments after the tool name.</param>
    /// <param name="stdout">The standard output.</param>
    /// <param name="stderr">The standard error.</param>
    /// <returns>The exit code: 0, 1 for a failure of the run, 2 for a usage error.</returns>
    public static int Execute(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr)
    {
        var lineBreak = Environment.NewLine;
        switch (new NetTestParser(SummaryPath.CanWrite).Parse(args))
        {
            case NetTestHelpRequest:
                stdout.Write(NetTestHelp.GetText(lineBreak) + lineBreak);
                stdout.Flush();
                return 0;
            case NetTestUsageError error:
                stderr.Write(error.FirstLine + lineBreak + NetTestHelp.GetText(lineBreak) + lineBreak);
                stderr.Flush();
                return NetTestUsageError.ExitCode;
            case NetTestRunRequest request:
                // The isolate options go first: they take effect only when the isolate is created.
                if (NetTestIsolate.Apply(request.Settings.IsolateArguments, stderr) is var rejected and not 0)
                {
                    return rejected;
                }

                using (var stop = new NetTestStop())
                using (new SignalHandlers(stop))
                {
                    var hooks = new NetTestRunHooks
                    {
                        Watchdog = NetTestWatchdogTimeouts.FromVariable(
                            Environment.GetEnvironmentVariable(NetTestWatchdogTimeouts.VariableName)),
                    };
                    return NetTestRun.Execute(request.Settings, stop, stdout, stderr, NetTestClock.Instance, hooks);
                }

            default:
                throw new InvalidOperationException("Unknown parse result.");
        }
    }

    /// <inheritdoc />
    public override void Run(ICollection<string> args) =>
        Environment.ExitCode = Execute(new List<string>(args), Console.Out, Console.Error);

    /// <inheritdoc />
    public override HelpScreen GenerateHelpScreen()
    {
        var helpScreen = new HelpScreen { TypeScreen = HelpScreen.ScreenTypes.Help };
        helpScreen.AddTitle(ToolInfo.Name);
        helpScreen.AddDescription(ToolInfo.Description);
        helpScreen.AddUsage(ToolInfo.Usage);
        helpScreen.AddPostOptionsLines(NetTestHelp.OptionLines);
        return helpScreen;
    }

    /// <summary>
    /// The handlers of Ctrl+C, Ctrl+Break (<see cref="Console.CancelKeyPress"/>) and SIGTERM. The first signal only
    /// cancels the default action and requests the stop of the run, which ends like after the duration with the status
    /// <c>stopped_by_signal</c>; a handler never calls the library. A second signal is left to the default action, so
    /// that a run that does not stop in time can still be killed.
    /// </summary>
    public sealed class SignalHandlers : IDisposable
    {
        private readonly NetTestStop _stop;
        private readonly PosixSignalRegistration? _termination;
        private int _signals;

        /// <summary>
        /// Initializes a new instance of the <see cref="SignalHandlers"/> class and installs the handlers.
        /// </summary>
        /// <param name="stop">The stop that the first signal requests.</param>
        public SignalHandlers(NetTestStop stop)
        {
            _stop = stop;
            Console.CancelKeyPress += OnCancelKeyPress;
            try
            {
                _termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnTermination);
            }
            catch (PlatformNotSupportedException)
            {
                // No SIGTERM on this platform: Ctrl+C still works.
            }
        }

        /// <summary>
        /// Takes a signal: requests the stop on the first one. The handlers call it; tests call it without a signal.
        /// </summary>
        /// <returns>True for the first signal, which cancels the default action; false for a later one.</returns>
        public bool First()
        {
            if (Interlocked.Increment(ref _signals) != 1)
            {
                return false;
            }

            _stop.RequestBySignal();
            return true;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Console.CancelKeyPress -= OnCancelKeyPress;
            _termination?.Dispose();
        }

        private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e) =>
            e.Cancel = First();

        private void OnTermination(PosixSignalContext context) =>
            context.Cancel = First();
    }
}
