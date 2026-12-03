// <copyright file="ProcessTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Every test starts the tool as a child process: once per test matrix is enough.

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs <c>dotnet DxFeed.Graal.Net.Tools.dll NetTest ...</c> as a child process: what belongs to a whole process (the
/// isolate options, the system properties of an isolate, the signals, the exit codes) cannot be proved in the process of
/// the tests. The signal tests run on Linux and macOS only: Ctrl+C and Ctrl+Break of a Windows console cannot be sent
/// to a child from a test, so they are not covered there.
/// </summary>
[TestFixture]
public class ProcessTest : LoopbackTestBase
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(30);

    [Test]
    public void AMalformedHeapSizeIsRejectedWithExitCode2()
    {
        using var child = Child.Start("p", "127.0.0.1:0", "-S", "10", "-Xmx64q");
        child.AssertExit(2);
        Assert.That(
            child.Stderr,
            Does.Contain("NetTest: the isolate rejected one of the options: -Xmx64q"));
    }

    [Test]
    public void AnUnknownIsolateOptionIsRejectedWithExitCode2()
    {
        using var child = Child.Start("p", "127.0.0.1:0", "-S", "10", "-XX:+NoSuchOption");
        child.AssertExit(2);
        Assert.That(
            child.Stderr,
            Does.Contain("NetTest: the isolate rejected one of the options: -XX:+NoSuchOption"));
    }

    [Test]
    public void IsolateOptionsAreAppliedAndListedInTheSummary()
    {
        var summary = Path.Combine(WorkDirectory, "isolate.json");
        using var child = Child.Start(
            "p",
            ":" + TestNetwork.GetFreePort(),
            "-S",
            "10",
            "-Xmx256m",
            "--duration",
            "2s",
            "--summary",
            summary);
        child.AssertExit(0);
        var document = ReadSummary(summary);
        Assert.Multiple(() =>
        {
            Assert.That(document.GetProperty("status").GetString(), Is.EqualTo("ok"));
            Assert.That(
                document.GetProperty("config").GetProperty("isolate_arguments").EnumerateArray().Select(e => e.GetString()),
                Is.EqualTo(new[] { "-Xmx256m" }));
        });
    }

    [TestCase("127.0.0.1:{0}[login=entitle:SECRETTOKEN42]", 0)]
    [TestCase("alice:SECRETPASS43@127.0.0.1:{0}", 1)]
    public void TheCredentialsOfTheAddressStayOutOfTheSummaryAndTheLinesOfTheTool(string address, int exitCode)
    {
        // The native log of the library on stderr may name the login; the lines of the tool and the summary may not.
        var summary = Path.Combine(WorkDirectory, "credentials.json");
        using var child = Child.Start(
            "c",
            string.Format(CultureInfo.InvariantCulture, address, TestNetwork.GetFreePort()),
            "-S",
            "10",
            "--duration",
            "3s",
            "--summary",
            summary);
        child.AssertExit(exitCode);
        var document = ReadSummary(summary);
        var lines = child.Stderr.Split('\n').Where(line => line.StartsWith("NetTest:", StringComparison.Ordinal)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(document.GetRawText(), Does.Not.Contain("SECRET"));
            Assert.That(lines, Has.None.Contains("SECRET"));
            Assert.That(child.Stdout, Does.Not.Contain("SECRET"));
        });
        if (exitCode != 0)
        {
            Assert.That(lines, Has.Some.Contains("alice:***"), child.Describe());
        }
    }

    [Test]
    public void AConsumerEndsWithNanoMissingWhenTheProducerHasNoNanoseconds()
    {
        // -D is global to an isolate, so the producer without nanoseconds is a process of its own.
        var port = TestNetwork.GetFreePort();
        var summary = Path.Combine(WorkDirectory, "nano.json");
        using var producer = Child.Start(
            "p",
            ":" + port,
            "-S",
            "20",
            "-r",
            "*/1k",
            "--batch",
            "10",
            "-Ddxscheme.nanoTime=false",
            "--duration",
            "80s");
        WaitForPort(producer, port);
        using var consumer = Child.Start("c", "127.0.0.1:" + port, "-S", "20", "--duration", "60s", "--summary", summary);
        consumer.AssertExit(1);
        var document = ReadSummary(summary);
        Assert.Multiple(() =>
        {
            Assert.That(document.GetProperty("status").GetString(), Is.EqualTo("nano_missing"));
            Assert.That(consumer.Stderr, Does.Contain("NetTest: nano_missing:"));
        });
    }

    [Test]
    public void AnOccupiedMetricsPortEndsTheRunWithExitCode1BeforeAnyEndpoint()
    {
        var occupied = new TcpListener(IPAddress.Loopback, 0);
        occupied.Start();
        try
        {
            var port = ((IPEndPoint)occupied.LocalEndpoint).Port;
            var summary = Path.Combine(WorkDirectory, "metrics.json");

            // An address the endpoint rejects: its error would come first if an endpoint were created before the bind.
            using var child = Child.Start(
                "c",
                "127.0.0.1:notaport",
                "-S",
                "10",
                "--metrics-port",
                "127.0.0.1:" + port,
                "--summary",
                summary);
            child.AssertExit(1);
            var document = ReadSummary(summary);
            Assert.Multiple(() =>
            {
                Assert.That(document.GetProperty("status").GetString(), Is.EqualTo("error"));
                Assert.That(child.Stderr, Does.Contain("NetTest: cannot bind the metrics port 127.0.0.1:" + port));
                Assert.That(child.Stdout, Does.Not.Contain("NetTestMetrics"));
                Assert.That(document.GetProperty("intervals").GetArrayLength(), Is.Zero);
            });
        }
        finally
        {
            occupied.Stop();
        }
    }

    [Test]
    public void SigintDuringTheRunEndsItWithStoppedBySignalAndTheCompleteSummary()
    {
        IgnoreWithoutPosixSignals();
        var (child, summary) = StartProducer("sigint.json");
        using (child)
        {
            Signal(child, "INT");
            child.AssertExit(0, SignalTimeout);
            var document = ReadSummary(summary);
            Assert.Multiple(() =>
            {
                Assert.That(document.GetProperty("status").GetString(), Is.EqualTo("stopped_by_signal"));
                Assert.That(document.GetProperty("exit_code").GetInt32(), Is.EqualTo(0));
                Assert.That(document.GetProperty("intervals").GetArrayLength(), Is.GreaterThan(0));

                // A signal is not an error: no error line. The rest of stderr is free (the native log goes there).
                Assert.That(child.Stderr, Does.Not.Contain("NetTest:"));
            });
            AssertLines(child.Stdout, "Producer");
        }
    }

    [Test]
    public void SigtermDuringTheRunEndsItWithStoppedBySignalAndTheCompleteSummary()
    {
        IgnoreWithoutPosixSignals();
        var (child, summary) = StartProducer("sigterm.json");
        using (child)
        {
            Signal(child, "TERM");
            child.AssertExit(0, SignalTimeout);
            var document = ReadSummary(summary);
            Assert.Multiple(() =>
            {
                Assert.That(document.GetProperty("status").GetString(), Is.EqualTo("stopped_by_signal"));
                Assert.That(document.GetProperty("intervals").GetArrayLength(), Is.GreaterThan(0));
            });
        }
    }

    [Test]
    public void TwoSigintsInARowEndTheProcessAtOnce()
    {
        // Whether the second signal comes before the run has ended is a race: either the default action kills the
        // process (a non-zero code), or the run has ended already and the summary is complete. SignalHandlersTest pins
        // the decision itself: only the first signal cancels the default action.
        IgnoreWithoutPosixSignals();
        var (child, summary) = StartProducer("twice.json");
        using (child)
        {
            Signal(child, "INT");
            Signal(child, "INT", mayHaveEnded: true);
            Assert.That(child.WaitForExit(SignalTimeout), Is.True, "the process did not end\n" + child.Describe());
            if (child.ExitCode == 0)
            {
                var document = ReadSummary(summary);
                Assert.That(document.GetProperty("status").GetString(), Is.EqualTo("stopped_by_signal"));
            }
        }
    }

    [Test]
    public void SigintWhileTheSymbolsAreBuiltEndsTheRunWithStoppedBySignal()
    {
        IgnoreWithoutPosixSignals();
        var summary = Path.Combine(WorkDirectory, "symbols.json");

        // The metrics line is printed after the handlers are in place and before the symbols are built.
        using var child = Child.Start(
            "p",
            ":" + TestNetwork.GetFreePort(),
            "-S",
            "20000000",
            "--metrics-port",
            "127.0.0.1:0",
            "--summary",
            summary);
        Assert.That(child.WaitForStdout("NetTestMetrics-", Timeout), Is.True, child.Describe());
        Signal(child, "INT");
        child.AssertExit(0, SignalTimeout);
        Assert.That(ReadSummary(summary).GetProperty("status").GetString(), Is.EqualTo("stopped_by_signal"));
    }

    private static void IgnoreWithoutPosixSignals()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && !RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Assert.Ignore("Signals are sent with kill: Linux and macOS only; Ctrl+Break of Windows is not covered.");
        }
    }

    private static void Signal(Child child, string signal, bool mayHaveEnded = false)
    {
        var info = new ProcessStartInfo("kill") { UseShellExecute = false };
        info.ArgumentList.Add("-" + signal);
        info.ArgumentList.Add(child.Pid.ToString(CultureInfo.InvariantCulture));
        using var kill = Process.Start(info)!;
        Assert.That(kill.WaitForExit(10_000), Is.True, "kill -" + signal + " did not end");
        if (mayHaveEnded && kill.ExitCode != 0)
        {
            // The run ended after an earlier signal before this one came: kill finds no process.
            Assert.That(
                child.WaitForExit(SignalTimeout),
                Is.True,
                "kill -" + signal + " failed, but the process is still running\n" + child.Describe());
            return;
        }

        Assert.That(kill.ExitCode, Is.Zero, "kill -" + signal);
    }

    private static void WaitForPort(Child child, int port)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            Assert.That(child.HasExited, Is.False, "the process ended before it listened\n" + child.Describe());
            try
            {
                using var client = new TcpClient();
                client.Connect(IPAddress.Loopback, port);
                return;
            }
            catch (SocketException)
            {
                Thread.Sleep(100);
            }
        }

        Assert.Fail("the process did not listen on " + port + "\n" + child.Describe());
    }

    private static JsonElement ReadSummary(string path)
    {
        Assert.That(File.Exists(path), Is.True, "the summary file " + path);
        var document = JsonDocument.Parse(File.ReadAllBytes(path)).RootElement;
        Assert.That(JsonSchemaValidator.Validate(Schema, document), Is.Empty, "the summary against the schema");
        return document;
    }

    /// <summary>
    /// Starts a producer that runs long, waits until it listens and has printed a statistics block.
    /// </summary>
    private (Child Child, string Summary) StartProducer(string summaryName)
    {
        var port = TestNetwork.GetFreePort();
        var summary = Path.Combine(WorkDirectory, summaryName);
        var child = Child.Start("p", ":" + port, "-S", "20", "-r", "*/1k", "--batch", "10", "-s", "1s", "--duration", "80s", "--summary", summary);
        try
        {
            WaitForPort(child, port);
            Assert.That(child.WaitForStdout("NetTestProducerSide-", Timeout), Is.True, child.Describe());
        }
        catch
        {
            child.Dispose();
            throw;
        }

        return (child, summary);
    }

    /// <summary>
    /// A child process: the tool run by the same <c>dotnet</c> that runs the tests, from the directory of the tests,
    /// where the build of the project reference puts it. Killed at the end if it still runs.
    /// </summary>
    private sealed class Child : IDisposable
    {
        private readonly Process _process;
        private readonly object _lock = new();
        private readonly StringBuilder _stdout = new();
        private readonly StringBuilder _stderr = new();
        private readonly string _command;

        private Child(Process process, string command)
        {
            _process = process;
            _command = command;
        }

        public int Pid =>
            _process.Id;

        public bool HasExited =>
            _process.HasExited;

        public int ExitCode =>
            _process.ExitCode;

        public string Stdout
        {
            get
            {
                lock (_lock)
                {
                    return _stdout.ToString();
                }
            }
        }

        public string Stderr
        {
            get
            {
                lock (_lock)
                {
                    return _stderr.ToString();
                }
            }
        }

        public static Child Start(params string[] toolArguments)
        {
            var dll = Path.Combine(AppContext.BaseDirectory, "DxFeed.Graal.Net.Tools.dll");
            Assert.That(File.Exists(dll), Is.True, "the tool is built next to the tests: " + dll);
            var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            var info = new ProcessStartInfo(string.IsNullOrEmpty(dotnet) ? "dotnet" : dotnet!)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = AppContext.BaseDirectory,
            };
            info.ArgumentList.Add(dll);
            info.ArgumentList.Add("NetTest");
            foreach (var argument in toolArguments)
            {
                info.ArgumentList.Add(argument);
            }

            var process = new Process { StartInfo = info };
            var child = new Child(process, "dotnet " + string.Join(' ', info.ArgumentList));
            process.OutputDataReceived += (_, e) => child.Append(child._stdout, e.Data);
            process.ErrorDataReceived += (_, e) => child.Append(child._stderr, e.Data);
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return child;
        }

        public bool WaitForExit(TimeSpan timeout)
        {
            if (!_process.WaitForExit(timeout))
            {
                return false;
            }

            _process.WaitForExit(); // the output has been read to its end
            return true;
        }

        public bool WaitForStdout(string text, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline && !HasExited)
            {
                if (Stdout.Contains(text, StringComparison.Ordinal))
                {
                    return true;
                }

                Thread.Sleep(50);
            }

            return Stdout.Contains(text, StringComparison.Ordinal);
        }

        public void AssertExit(int code, TimeSpan? timeout = null)
        {
            if (!WaitForExit(timeout ?? Timeout))
            {
                Assert.Fail("the process did not end\n" + Describe());
            }

            Assert.That(ExitCode, Is.EqualTo(code), Describe());
        }

        public string Describe() =>
            $"{_command}\nstdout:\n{Stdout}\nstderr:\n{Stderr}";

        public void Dispose()
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(true);
                    _process.WaitForExit(10_000);
                }
            }
            catch (InvalidOperationException)
            {
                // Ended already.
            }

            _process.Dispose();
        }

        private void Append(StringBuilder to, string? line)
        {
            if (line == null)
            {
                return;
            }

            lock (_lock)
            {
                to.Append(line).Append('\n');
            }
        }
    }
}

#endif
