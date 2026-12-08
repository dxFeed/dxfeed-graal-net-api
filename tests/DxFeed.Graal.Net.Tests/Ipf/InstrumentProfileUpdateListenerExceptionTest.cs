// <copyright file="InstrumentProfileUpdateListenerExceptionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Tests.Ipf;

/// <summary>
/// An exception thrown by an update listener of an instrument profile collector. An exception that leaves the native
/// callback ends the process, so the listener runs in a child process: DxFeed.Graal.Net.IsolateHost with its
/// option <c>--ipf-throwing-listener</c>, built for the same framework as the tests.
/// </summary>
[TestFixture]
public class InstrumentProfileUpdateListenerExceptionTest
{
    private const string Option = "--ipf-throwing-listener";
    private const string ListenerMessage = "message-of-the-listener-exception";
    private static readonly TimeSpan HostTimeout = TimeSpan.FromSeconds(90);

    [Test]
    public void TheProcessSurvivesAndLaterUpdatesStillArrive()
    {
        var (exitCode, stdout, stderr) = RunHost();
        var output = $"exit code {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}";
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(0), output);
            Assert.That(stdout, Does.Contain("notifiedAfterException=True"), output);
            Assert.That(
                stderr,
                Does.Contain("Exception in user InstrumentProfileUpdateListener: System.InvalidOperationException"),
                output);
            Assert.That(stderr, Does.Not.Contain(ListenerMessage), "The message of the exception is not printed");
        });
    }

    private static (int ExitCode, string Stdout, string Stderr) RunHost()
    {
        var directory = typeof(InstrumentProfileUpdateListenerExceptionTest).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "IsolateHostDirectory").Value!;
        ProcessStartInfo startInfo;
        if (RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal))
        {
            startInfo = new ProcessStartInfo(Path.Combine(directory, "DxFeed.Graal.Net.IsolateHost.exe"), Option);
        }
        else
        {
            var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            var dll = Path.Combine(directory, "DxFeed.Graal.Net.IsolateHost.dll");
            startInfo = new ProcessStartInfo(
                string.IsNullOrEmpty(dotnet) ? "dotnet" : dotnet!,
                "\"" + dll + "\" " + Option);
        }

        startInfo.WorkingDirectory = directory;
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.CreateNoWindow = true;

        using var process = Process.Start(startInfo)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit((int)HostTimeout.TotalMilliseconds))
        {
            process.Kill();
            Assert.Fail($"The host did not exit in {HostTimeout}: {startInfo.FileName} {startInfo.Arguments}");
        }

        process.WaitForExit();
        TestContext.Out.WriteLine($"{startInfo.FileName} {startInfo.Arguments}\nstdout:\n{stdout.Result}\nstderr:\n{stderr.Result}");
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
