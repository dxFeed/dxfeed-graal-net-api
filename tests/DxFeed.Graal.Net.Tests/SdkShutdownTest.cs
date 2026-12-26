// <copyright file="SdkShutdownTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Tests;

/// <summary>
/// The graceful shutdown of the native library. It cannot be undone, so it runs in a child process:
/// DxFeed.Graal.Net.IsolateHost with its option <c>--graceful-shutdown</c>, built for the same framework as the tests.
/// </summary>
[TestFixture]
public class SdkShutdownTest
{
    private const string Option = "--graceful-shutdown";
    private static readonly TimeSpan HostTimeout = TimeSpan.FromSeconds(120);

    [Test]
    public void TheShutdownStopsTheListenersClosesTheEndpointsAndEndsThePolls()
    {
        var (exitCode, stdout, output) = RunHost();
        Assert.Multiple(() =>
        {
            Assert.That(Value(stdout, "listenerCalled"), Is.EqualTo("True"), output);
            Assert.That(
                Value(stdout, "callFromListener"),
                Is.EqualTo(typeof(InvalidOperationException).FullName),
                "A call from a listener throws instead of waiting for itself" + "\n" + output);
            Assert.That(Value(stdout, "isShutdownBefore"), Is.EqualTo("False"), output);
            Assert.That(
                Value(stdout, "heldShutdownInTime"),
                Is.EqualTo("False"),
                "The timeout expires while a listener is in a call" + "\n" + output);
            Assert.That(Value(stdout, "shutdownInTime"), Is.EqualTo("True"), output);
            Assert.That(Value(stdout, "isShutdown"), Is.EqualTo("True"), output);
            Assert.That(Value(stdout, "endpointState"), Is.EqualTo("Closed"), output);
            Assert.That(
                Value(stdout, "closedNotifications"),
                Is.EqualTo("0"),
                "The listener is stopped before the endpoint is closed" + "\n" + output);
            Assert.That(Value(stdout, "pollEnded"), Is.EqualTo("True"), output);
            Assert.That(Value(stdout, "pollResult"), Is.EqualTo("null"), output);
            Assert.That(
                Value(stdout, "pendingRequest"),
                Is.EqualTo("JavaException"),
                "The task of a pending request completes while the shutdown waits for a listener" + "\n" + output);
            Assert.That(
                Value(stdout, "laterRequest"),
                Is.EqualTo("JavaException"),
                "The task of a request made after the shutdown does not wait forever" + "\n" + output);
            Assert.That(
                Value(stdout, "pendingHistoryRequest"),
                Is.EqualTo("JavaException"),
                "The shutdown ends a history request that the service does not answer" + "\n" + output);
            Assert.That(
                Value(stdout, "laterHistoryRequest"),
                Is.EqualTo("JavaException"),
                "A history request made after the shutdown does not wait forever" + "\n" + output);
            Assert.That(
                Value(stdout, "pollAfterShutdown"),
                Is.EqualTo("null"),
                "A queue created after the shutdown is closed from the start" + "\n" + output);
            Assert.That(Value(stdout, "closeAll"), Is.EqualTo("returned"), output);
            Assert.That(exitCode, Is.EqualTo(0), output);
        });
    }

    [Test]
    public void ANegativeTimeoutIsRejected()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SdkShutdown.Shutdown(TimeSpan.FromMilliseconds(-2)));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => SdkShutdown.Shutdown(TimeSpan.FromMilliseconds(int.MaxValue + 1.0)));
            Assert.That(SdkShutdown.IsShutdown, Is.False, "A rejected call does not start the shutdown");
        });
    }

    private static string? Value(string stdout, string key)
    {
        var prefix = key + "=";
        return stdout.Split('\n')
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))
            ?.Substring(prefix.Length);
    }

    private static (int ExitCode, string Stdout, string Output) RunHost()
    {
        var directory = typeof(SdkShutdownTest).Assembly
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
        var output = $"{startInfo.FileName} {startInfo.Arguments}\nexit code {process.ExitCode}\n" +
                     $"stdout:\n{stdout.Result}\nstderr:\n{stderr.Result}";
        TestContext.Out.WriteLine(output);
        return (process.ExitCode, stdout.Result, output);
    }
}
