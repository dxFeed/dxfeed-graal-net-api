// <copyright file="IsolateThreadExitTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// The detach of threads on exit in scenarios that need a process of their own: the thread that creates the isolate,
/// and a thread that exits after the application domain of the API is unloaded (.NET Framework). The unload of a domain
/// whose endpoints, listeners and requests are still active is here too. They run in DxFeed.Graal.Net.IsolateHost, built
/// for the same framework as the tests.
/// </summary>
[TestFixture]
public class IsolateThreadExitTest
{
    private static readonly TimeSpan HostTimeout = TimeSpan.FromSeconds(90);

    private static bool IsNetFramework =>
        RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal);

    [Test]
    public void TheThreadThatCreatesTheIsolateDetachesWhenItExits()
    {
        var (exitCode, stdout, stderr) = RunHost("--creating-thread-detach");
        var output = $"exit code {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}";
        Assert.Multiple(() =>
        {
            Assert.That(stdout, Does.Contain("laterDetachRegistered=True"), output);
            Assert.That(stdout, Does.Contain("creatorDetachRegistered=True"), output);
            Assert.That(exitCode, Is.EqualTo(0), output);
            Assert.That(stderr, Does.Not.Contain("Exception"), output);
        });
    }

    [Test]
    public void AThreadExitAfterTheUnloadOfTheDomainOfTheApiDoesNotFailTheProcess()
    {
        if (!IsNetFramework)
        {
            Assert.Ignore("Only .NET Framework has application domains to unload.");
        }

        var (exitCode, stdout, stderr) = RunHost("--appdomain-unload");
        var output = $"exit code {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}";
        Assert.Multiple(() =>
        {
            Assert.That(stdout, Does.Contain("threadExitedAfterUnload=True"), output);
            Assert.That(exitCode, Is.EqualTo(0), output);
            Assert.That(stderr, Does.Not.Contain("AppDomainUnloadedException"), output);
        });
    }

    [Test]
    public void TheUnloadOfADomainWithActiveCallbacksStopsThemAndLeavesTheOtherDomainsAlone()
    {
        if (!IsNetFramework)
        {
            Assert.Ignore("Only .NET Framework has application domains to unload.");
        }

        var (exitCode, stdout, stderr) = RunHost("--appdomain-unload-callbacks");
        var output = $"exit code {exitCode}\nstdout:\n{stdout}\nstderr:\n{stderr}";
        Assert.Multiple(() =>
        {
            foreach (var key in new[]
                     {
                         "otherDomainReceivesBefore", "callbacksBeforeUnload", "unloaded", "survived",
                         "otherDomainReceives", "newDomainReceives", "callbacksOfNewDomain", "secondUnloaded",
                     })
            {
                Assert.That(stdout, Does.Contain(key + "=True"), output);
            }

            Assert.That(exitCode, Is.EqualTo(0), output);
            Assert.That(stderr, Does.Not.Contain("AppDomainUnloadedException"), output);
        });
    }

    private static (int ExitCode, string Stdout, string Stderr) RunHost(string option)
    {
        var directory = typeof(IsolateThreadExitTest).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "IsolateHostDirectory").Value!;
        ProcessStartInfo startInfo;
        if (IsNetFramework)
        {
            startInfo = new ProcessStartInfo(Path.Combine(directory, "DxFeed.Graal.Net.IsolateHost.exe"), option);
        }
        else
        {
            var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            var dll = Path.Combine(directory, "DxFeed.Graal.Net.IsolateHost.dll");
            startInfo = new ProcessStartInfo(
                string.IsNullOrEmpty(dotnet) ? "dotnet" : dotnet!,
                "\"" + dll + "\" " + option);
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
        TestContext.Out.WriteLine(
            $"{startInfo.FileName} {startInfo.Arguments}\nstdout:\n{stdout.Result}\nstderr:\n{stderr.Result}");
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
