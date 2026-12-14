// <copyright file="LoggingListenerTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Tests.Logging;

/// <summary>
/// The listener of <see cref="Net.Logging.SetListener"/> with the native library. The listener is set once per process
/// and takes the console output of the library, so it runs in a child process: DxFeed.Graal.Net.IsolateHost with its
/// option <c>--logging-listener</c>, built for the same framework as the tests.
/// </summary>
[TestFixture]
public class LoggingListenerTest
{
    private const string Option = "--logging-listener";
    private const string Secret = "secret-marker-of-the-log";
    private static readonly TimeSpan HostTimeout = TimeSpan.FromSeconds(90);

    [Test]
    public void TheListenerReceivesTheNativeLogAndTheFailuresOfTheLibrary()
    {
        var (exitCode, stdout, stderr) = RunHost();
        var output = $"exit code {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}";
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(0), output);
            Assert.That(stdout, Does.Contain("secondSet=System.InvalidOperationException"), output);
            Assert.That(stdout, Does.Match(@"nativeEntries=[1-9]"), output);
            Assert.That(stdout, Does.Contain("Starting ClientSocketConnector to 127.0.0.1:1"), output);
            Assert.That(stdout, Does.Contain("libraryException=System.InvalidOperationException"), output);
            Assert.That(stdout, Does.Contain("libraryLevel=Error"), output);
            Assert.That(stdout, Does.Contain("stateListenerException=System.InvalidOperationException"), output);
            Assert.That(stdout, Does.Contain("thrownAfterOff=True"), output);
            Assert.That(stdout, Does.Contain("libraryEntriesAfterOff=0"), output);
            Assert.That(stdout, Does.Contain("secretSeen=False"), output);
            Assert.That(stdout, Does.Not.Contain(Secret), "An entry carries the secret");

            // The listener threw on its first entry: reported by type, and the log went on.
            Assert.That(
                stderr,
                Does.Contain("Exception in the logging listener: System.InvalidOperationException"),
                output);
            Assert.That(stderr, Does.Not.Contain(Secret), "The message of the exception is not printed");

            // The native library no longer writes its log to the console ("I 261214 121213.705 [main] QDFactory - ...").
            Assert.That(stderr + stdout, Does.Not.Match(@"(?m)^[IWE] \d{6} \d{6}"), output);
        });
    }

    private static (int ExitCode, string Stdout, string Stderr) RunHost()
    {
        var directory = typeof(LoggingListenerTest).Assembly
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
