// <copyright file="DiagnoseLoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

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
            Assert.Multiple(() =>
            {
                Assert.That(outcome.ExitCode, Is.EqualTo(0), outcome.ToString());
                Assert.That(outcome.Stdout, Does.Contain("Verdict: DATA"));
                Assert.That(outcome.Stdout, Does.Contain("CONNECTING -> CONNECTED"));
                Assert.That(outcome.Stdout, Does.Match(@"Quote: \d+ events, the first one \d+ ms after the connect"));
                Assert.That(outcome.Stdout, Does.Contain("Quote AAPL: "));
                Assert.That(outcome.Stdout, Does.Contain("=== QD"));
                Assert.That(
                    outcome.Stdout.Replace("\r\n", "\n"),
                    Does.StartWith(File.ReadAllText(report)));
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
    }
}

#endif
