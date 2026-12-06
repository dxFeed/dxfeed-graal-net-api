// <copyright file="DiagnoseLoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Tools.Diagnose;

namespace DxFeed.Graal.Net.Tests.Diagnose;

/// <summary>
/// Runs the Diagnose tool against a local publisher and against a port where nothing listens, and checks the verdict,
/// the exit code, the report and that no credential reaches the output.
/// </summary>
[TestFixture]
public class DiagnoseLoopbackTest
{
    private const string Token = "SECRETTOKEN42";

    [Test]
    public void AnUnreachableAddressCannotConnectAndHidesItsCredentials()
    {
        var port = TestNetwork.GetFreePort();
        var outcome = Run($"127.0.0.1:{port}[login=entitle:{Token}]", "Quote", "AAPL");
        Assert.Multiple(() =>
        {
            Assert.That(outcome.ExitCode, Is.EqualTo(4), outcome.ToString());
            Assert.That(outcome.Stdout, Does.Contain("Verdict: CANNOT CONNECT"));
            Assert.That(outcome.Stdout, Does.Contain($"127.0.0.1:{port}: resolved to 1 IP address(es)"));
            Assert.That(outcome.Stdout, Does.Contain("Hint: Last connection error: connect to"));
            Assert.That(outcome.Stdout, Does.Contain("[login=***]"));
            Assert.That(outcome.Stdout + outcome.Stderr, Does.Not.Contain(Token));
        });
    }

    [Test]
    public void ALocalEndpointWithEventsGivesDataAndTheReportIsTheOutput()
    {
        using var server = new Server(publish: true);
        var report = Path.Combine(Path.GetTempPath(), "diagnose-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var outcome = Run(server.Address, "Quote", "AAPL", "--report", report);
            var stdout = outcome.Stdout.Replace("\r\n", "\n");
            Assert.Multiple(() =>
            {
                Assert.That(outcome.ExitCode, Is.EqualTo(0), outcome.ToString());
                Assert.That(stdout, Does.Contain("    127.0.0.1: TCP connected in "));

                // The tool prints the transitions the endpoint reports, and a fast connect may come as NOT_CONNECTED ->
                // CONNECTED without CONNECTING in between.
                Assert.That(stdout, Does.Match(@"(?m)^  \d{8}-\d{6}\.\d{3} (NOT_CONNECTED|CONNECTING) -> CONNECTED$"));
                Assert.That(stdout, Does.Match(@"Quote: \d+ events, the first one \d+ ms after the connect"));
                Assert.That(stdout, Does.Contain("Quote AAPL: "));

                // The sections of the report of the C++ tool, in its order.
                Assert.That(
                    SectionsInOrder(
                        stdout,
                        "Diagnose ",
                        "Duration: ",
                        "dxFeed Graal .NET API: ",
                        "Graal Native SDK: ",
                        "Platform: ",
                        "=== Address: " + server.Address,
                        "Network probe (",
                        "Endpoint:",
                        "Events:",
                        "Last event per symbol:",
                        "Verdict: DATA",
                        "=== QD",
                        "QD: "),
                    Is.True,
                    stdout);

                // The report is the output, without the line that names the report.
                Assert.That(stdout, Is.EqualTo(File.ReadAllText(report) + "The report is written to " + report + "\n"));
            });
        }
        finally
        {
            File.Delete(report);
        }
    }

    [Test]
    public void SomeSymbolsWithoutEventsArePartialData()
    {
        using var server = new Server(publish: true);
        var outcome = Run(server.Address, "Quote", "AAPL,IBM");
        Assert.Multiple(() =>
        {
            Assert.That(outcome.ExitCode, Is.EqualTo(2), outcome.ToString());
            Assert.That(outcome.Stdout, Does.Contain("Verdict: PARTIAL DATA"));
            Assert.That(outcome.Stdout, Does.Contain("  no events: Quote IBM"));
        });
    }

    [Test]
    public void ALocalEndpointWithoutEventsIsConnectedNoDataAndComparesWithTheOther()
    {
        using var silent = new Server(publish: false);
        using var server = new Server(publish: true);
        var outcome = Run(silent.Address, "Quote", "AAPL", "--compare", server.Address);
        Assert.Multiple(() =>
        {
            // The exit code is the worse of the two verdicts.
            Assert.That(outcome.ExitCode, Is.EqualTo(3), outcome.ToString());
            Assert.That(outcome.Stdout, Does.Contain("Verdict: CONNECTED, NO DATA"));
            Assert.That(outcome.Stdout, Does.Contain("Verdict: DATA"));
            Assert.That(outcome.Stdout, Does.Contain("=== Comparison"));
            Assert.That(outcome.Stdout, Does.Contain($"  only from {server.Address}: Quote AAPL"));
            Assert.That(outcome.Stdout, Does.Contain("  The verdicts differ."));
        });
    }

    [Test]
    public void TheCredentialsOfBothAddressesAndOfThePropertiesReachNeitherTheOutputNorTheReport()
    {
        using var server = new Server(publish: true);
        var unreachable = $"127.0.0.1:{TestNetwork.GetFreePort()}[user=alice,password=PASS46]";
        var report = Path.Combine(Path.GetTempPath(), "diagnose-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            // A value with a blank: the whole of it is hidden, not only its first word.
            var outcome = Run(
                server.Address + $"[login=entitle:{Token}]",
                "Quote",
                "AAPL",
                "--compare",
                unreachable,
                "--properties",
                "dxfeed.password=PROPWORD tail47x",
                "--report",
                report);
            var everything = outcome.Stdout + outcome.Stderr + File.ReadAllText(report);
            Assert.Multiple(() =>
            {
                Assert.That(outcome.ExitCode, Is.EqualTo(4), outcome.ToString());
                Assert.That(outcome.Stdout, Does.Contain("Properties: dxfeed.password=***"));
                Assert.That(outcome.Stdout, Does.Contain("[user=***,password=***]"));
                foreach (var secret in new[] { Token, "entitle", "alice", "PASS46", "PROPWORD", "tail47x" })
                {
                    Assert.That(everything, Does.Not.Contain(secret));
                }
            });
        }
        finally
        {
            File.Delete(report);
        }
    }

    [Test]
    public void AHostThatDoesNotResolveCannotResolve()
    {
        // The .invalid top-level domain never resolves (RFC 6761).
        var outcome = Run("nosuchhost.invalid:7300", "Quote", "AAPL");
        Assert.Multiple(() =>
        {
            Assert.That(outcome.ExitCode, Is.EqualTo(5), outcome.ToString());
            Assert.That(outcome.Stdout, Does.Contain("nosuchhost.invalid:7300: DNS failed: "));
            Assert.That(outcome.Stdout, Does.Contain("Verdict: CANNOT RESOLVE"));
        });
    }

    [TestCase("NoSuchEvent", "1")]
    [TestCase("Quote", "0")]
    public void AWrongArgumentIsExitCode1AndItsCredentialsAreHidden(string types, string duration)
    {
        var outcome = Run($"127.0.0.1:1[login=entitle:{Token}]", types, "AAPL", "--duration", duration);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.ExitCode, Is.EqualTo(1), outcome.ToString());
            Assert.That(outcome.Stdout, Is.Empty);
            Assert.That(outcome.Stderr, Is.Not.Empty);
            Assert.That(outcome.Stderr, Does.Not.Contain(Token));
        });
    }

    private static Outcome Run(string address, string types, string symbols, params string[] options)
    {
        var args = new DiagnoseArgs { Address = address, Types = types, Symbols = symbols, Duration = 2 };
        for (var i = 0; i + 1 < options.Length; i += 2)
        {
            switch (options[i])
            {
                case "--report":
                    args.Report = options[i + 1];
                    break;
                case "--compare":
                    args.Compare = options[i + 1];
                    break;
                case "--properties":
                    args.Properties = options[i + 1];
                    break;
                case "--duration":
                    args.Duration = int.Parse(options[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                    break;
            }
        }

        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var code = DiagnoseTool.Execute(args, stdout, stderr);
        return new Outcome(code, stdout.ToString(), stderr.ToString());
    }

    private static bool SectionsInOrder(string text, params string[] sections)
    {
        var at = 0;
        foreach (var section in sections)
        {
            at = text.IndexOf(section, at, StringComparison.Ordinal);
            if (at < 0)
            {
                return false;
            }

            at += section.Length;
        }

        return true;
    }

    private sealed record Outcome(int ExitCode, string Stdout, string Stderr);

    /// <summary>
    /// A local publisher on a free port that publishes a quote of AAPL every 50 ms, or nothing.
    /// </summary>
    private sealed class Server : IDisposable
    {
        private readonly DXEndpoint _endpoint;
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _publishing;

        public Server(bool publish)
        {
            var port = TestNetwork.GetFreePort();
            _endpoint = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.Publisher).Build();
            _endpoint.Connect($":{port}[bindAddr=127.0.0.1]");
            Address = $"127.0.0.1:{port}";
            WaitUntilListening();
            _publishing = publish
                ? Task.Run(async () =>
                {
                    while (!_stop.IsCancellationRequested)
                    {
                        _endpoint.GetPublisher().PublishEvents(new Quote("AAPL") { BidPrice = 1, AskPrice = 2 });
                        await Task.Delay(50).ConfigureAwait(false);
                    }
                })
                : Task.CompletedTask;
        }

        public string Address { get; }

        public void Dispose()
        {
            _stop.Cancel();
            _publishing.Wait();
            _endpoint.CloseAndAwaitTermination();
            _endpoint.Dispose();
            _stop.Dispose();
        }

        // The server socket binds in the background after Connect: until it listens, the network probe of the tool
        // is refused.
        private void WaitUntilListening()
        {
            var timeout = TimeSpan.FromSeconds(10);
            var stopwatch = Stopwatch.StartNew();
            while (!_endpoint.GetConnectors().Any(c =>
                       c.Kind == MessageConnectorKind.ServerSocket && c.State == MessageConnectorState.Connected))
            {
                if (stopwatch.Elapsed > timeout)
                {
                    _endpoint.CloseAndAwaitTermination();
                    _endpoint.Dispose();
                    _stop.Dispose();
                    Assert.Fail($"The server socket does not listen in {timeout}");
                }

                Thread.Sleep(20);
            }
        }
    }
}

#endif
