// <copyright file="IsolateArgumentsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests;

/// <summary>
/// The isolate arguments and the SDK version. The isolate of the test process exists already, so the arguments are
/// tested in a child process: DxFeed.Graal.Net.IsolateHost, built for the same framework as the tests.
/// </summary>
[TestFixture]
public class IsolateArgumentsTest
{
    /// <summary>
    /// The version of the DxFeed.Graal.Native package in src/DxFeed.Graal.Net/DxFeed.Graal.Net.csproj.
    /// </summary>
    private const string PinnedNativeVersion = "3.20.0";

    private const int HostCreated = 0;
    private const int HostGraalError = 3;
    private const int HostOtherError = 4;
    private static readonly TimeSpan HostTimeout = TimeSpan.FromSeconds(60);

    [Test]
    public void SettingTheArgumentsAfterTheIsolateIsCreatedThrows()
    {
        SdkVersion.Get(); // the isolate exists after this call, whichever test runs first
        Assert.Throws<InvalidOperationException>(() => IsolateArguments.Set("-Xmx256m"));
        Assert.Throws<InvalidOperationException>(() => IsolateArguments.Set());
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => IsolateArguments.Set(null!));
        Assert.Throws<ArgumentException>(() => IsolateArguments.Set("-Xmx256m", null!));
        Assert.Throws<ArgumentException>(() => IsolateArguments.Set("-Dname=a\0b"));
    }

    [Test]
    public void TheSdkVersionIsThePinnedPackageVersion() =>
        Assert.That(SdkVersion.Get(), Does.StartWith(PinnedNativeVersion));

    [Test]
    public void NoArgumentsStillCreateTheIsolate()
    {
        var (exitCode, output) = RunHost();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(HostCreated), output);
            Assert.That(Value(output, "sdkVersion"), Does.StartWith(PinnedNativeVersion), output);
            Assert.That(
                long.TryParse(Value(output, "heapMaxBytes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var max)
                    ? max
                    : -1,
                Is.GreaterThan(0),
                output);
        });
    }

    [Test]
    public void TheMaxHeapArgumentSetsTheMaxHeap()
    {
        var (exitCode, output) = RunHost("-Xmx256m");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(HostCreated), output);
            Assert.That(
                Value(output, "heapMaxBytes"),
                Is.EqualTo((256L * 1024 * 1024).ToString(CultureInfo.InvariantCulture)),
                output);
        });
    }

    [Test]
    public void AnUnknownOptionFailsTheCreationWithError22()
    {
        var (exitCode, output) = RunHost("-XX:+NoSuchOption");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(HostGraalError), output);
            Assert.That(
                Value(output, "graalErrorCode"),
                Is.EqualTo(((int)GraalErrorCode.ArgumentParsingFailed).ToString(CultureInfo.InvariantCulture)),
                output);
            Assert.That(
                Value(output, "setAfterFailure"),
                Is.EqualTo(typeof(InvalidOperationException).FullName),
                "Setting the arguments after a failed creation throws: the creation is not retried");
            Assert.That(
                Value(output, "callAfterFailure"),
                Is.EqualTo(
                    $"{typeof(InvalidOperationException).FullName}/inner={typeof(GraalException).FullName}/same"),
                "A call after a failed creation throws one clear exception with the first failure inside");
        });
    }

    [Test]
    public void SettingTheArgumentsAgainReplacesTheOnesSetBefore()
    {
        var (exitCode, output) = RunHost("-XX:+NoSuchOption", "--then", "-Xmx256m");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(HostCreated), output);
            Assert.That(
                Value(output, "heapMaxBytes"),
                Is.EqualTo((256L * 1024 * 1024).ToString(CultureInfo.InvariantCulture)),
                output);
        });
    }

    [Test]
    public void ASystemPropertyThatFailsFailsTheCreationWithItsJavaException()
    {
        // The variable DXFEED_ gives the system property with an empty name, which Java refuses.
        var (exitCode, output) = RunHost(new Dictionary<string, string> { ["DXFEED_"] = "x" });
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(HostOtherError), output);
            Assert.That(
                Value(output, "exception"),
                Does.StartWith(typeof(JavaException).FullName + ":"),
                "The exception of the property, not one of a recursive creation of the isolate");
        });
    }

    /// <summary>
    /// Returns the value of a <c>key=value</c> line of the host output, or <c>null</c> if there is no such line.
    /// </summary>
    private static string? Value(string output, string key)
    {
        var prefix = key + "=";
        return output.Split('\n')
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))
            ?.Substring(prefix.Length);
    }

    private static (int ExitCode, string Output) RunHost(params string[] isolateArguments) =>
        RunHost(new Dictionary<string, string>(), isolateArguments);

    private static (int ExitCode, string Output) RunHost(
        IDictionary<string, string> environment,
        params string[] isolateArguments)
    {
        var directory = typeof(IsolateArgumentsTest).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "IsolateHostDirectory").Value!;
        var arguments = string.Join(" ", isolateArguments.Select(a => "\"" + a + "\""));
        ProcessStartInfo startInfo;
        if (RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal))
        {
            startInfo = new ProcessStartInfo(Path.Combine(directory, "DxFeed.Graal.Net.IsolateHost.exe"), arguments);
        }
        else
        {
            var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            var dll = Path.Combine(directory, "DxFeed.Graal.Net.IsolateHost.dll");
            startInfo = new ProcessStartInfo(
                string.IsNullOrEmpty(dotnet) ? "dotnet" : dotnet!,
                "\"" + dll + "\" " + arguments);
        }

        startInfo.WorkingDirectory = directory;
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.CreateNoWindow = true;
        foreach (var variable in environment)
        {
            startInfo.EnvironmentVariables[variable.Key] = variable.Value;
        }

        using var process = Process.Start(startInfo)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit((int)HostTimeout.TotalMilliseconds))
        {
            process.Kill();
            Assert.Fail($"The host did not exit in {HostTimeout}: {startInfo.FileName} {startInfo.Arguments}");
        }

        process.WaitForExit();
        var output = $"{startInfo.FileName} {startInfo.Arguments}\nstdout:\n{stdout.Result}\nstderr:\n{stderr.Result}";
        TestContext.Out.WriteLine(output);
        return (process.ExitCode, output);
    }
}
