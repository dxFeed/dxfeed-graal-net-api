// <copyright file="CliVectorsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs the command lines of <c>cli-vectors.json</c> in process on the parser: no run, no isolate.
/// </summary>
[TestFixture]
public class CliVectorsTest
{
    private static readonly JsonElement Vectors = NetTestKit.Json("cli-vectors.json").GetProperty("vectors");

    private static IEnumerable<TestCaseData> Applicable() =>
        Vectors.EnumerateArray()
            .Where(NetTestKit.Applies)
            .Select(v => new TestCaseData(v).SetName(
                "CliVector(" + string.Join(" ", v.GetProperty("args").EnumerateArray().Select(a => a.GetString())) + ")"));

    private static NetTestParser NewParser() =>
        new(SummaryPath.CanWrite);

    private static NetTestParseResult Parse(params string[] args) =>
        NewParser().Parse(args);

    private static NetTestSettings Settings(params string[] args)
    {
        var result = Parse(args);
        Assert.That(result, Is.TypeOf<NetTestRunRequest>(), string.Join(" ", args) + ": " + result);
        return ((NetTestRunRequest)result).Settings;
    }

    private static NetTestUsageError Rejected(params string[] args)
    {
        var result = Parse(args);
        Assert.That(result, Is.TypeOf<NetTestUsageError>(), string.Join(" ", args));
        return (NetTestUsageError)result;
    }

    /// <summary>
    /// The value of a setting by its name in the config of the summary file; null is an absent value.
    /// </summary>
    private static object? SettingOf(NetTestSettings s, string key)
    {
        var producer = s.Mode == NetTestMode.Producer;
        return key switch
        {
            "side" => producer ? "producer" : "consumer",
            "address" => s.Address,
            "symbols" => s.Symbols,
            "symbols_source" => s.SymbolsFile != null ? "file" : "generated",
            "instances" => (long)s.Instances,
            "rate_limit" => producer ? s.RateLimit : null,
            "batch" => producer ? (long)s.Batch : null,
            "event" => s.Event.ToString(),
            "collector" => s.Collector?.ToString().ToLowerInvariant(),
            "role" => RoleText(s.Role),
            "reuse" => producer ? s.Reuse : null,
            "period_ms" => s.PeriodMs,
            "warmup_ms" => s.WarmupMs,
            "duration_ms" => s.DurationMs,
            "name" => s.Name,
            "conflated" => s.Conflated,
            "isolate_arguments" => s.IsolateArguments.ToArray(),
            "delivery" => producer ? null : s.Delivery.ToString().ToLowerInvariant(),
            _ => throw new InvalidOperationException("Unknown setting " + key),
        };
    }

    private static string RoleText(NetTestRole role) =>
        role switch
        {
            NetTestRole.Publisher => "PUBLISHER",
            NetTestRole.StreamPublisher => "STREAM_PUBLISHER",
            NetTestRole.Feed => "FEED",
            _ => "STREAM_FEED",
        };

    private static void AssertSetting(JsonElement expected, object? actual, string key)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.Null:
                Assert.That(actual, Is.Null, key);
                break;
            case JsonValueKind.String:
                Assert.That(actual, Is.EqualTo(expected.GetString()), key);
                break;
            case JsonValueKind.True:
            case JsonValueKind.False:
                Assert.That(actual, Is.EqualTo(expected.GetBoolean()), key);
                break;
            case JsonValueKind.Number:
                Assert.That(Convert.ToInt64(actual, System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(expected.GetInt64()), key);
                break;
            case JsonValueKind.Array:
                Assert.That(
                    actual,
                    Is.EqualTo(expected.EnumerateArray().Select(e => e.GetString()).ToArray()),
                    key);
                break;
            default:
                Assert.Fail($"{key}: unexpected kind {expected.ValueKind}");
                break;
        }
    }

    [TestCaseSource(nameof(Applicable))]
    public void TheVectorGivesItsSettingsOrItsError(JsonElement vector)
    {
        var args = vector.GetProperty("args").EnumerateArray().Select(a => a.GetString()!).ToArray();
        var result = Parse(args);
        if (vector.GetProperty("exit").GetInt32() == 0)
        {
            if (vector.TryGetProperty("stdout_contains", out var line))
            {
                Assert.That(result, Is.TypeOf<NetTestHelpRequest>(), "help is asked for");
                var stdout = new StringWriter();
                var stderr = new StringWriter();
                Assert.Multiple(() =>
                {
                    Assert.That(NetTestTool.Execute(args, stdout, stderr), Is.EqualTo(0));
                    Assert.That(stdout.ToString(), Does.Contain(line.GetString()));
                    Assert.That(stderr.ToString(), Is.Empty);
                });
                return;
            }

            Assert.That(result, Is.TypeOf<NetTestRunRequest>(), "the command line is valid");
            if (vector.TryGetProperty("settings", out var settings))
            {
                var parsed = ((NetTestRunRequest)result).Settings;
                Assert.Multiple(() =>
                {
                    foreach (var setting in settings.EnumerateObject())
                    {
                        AssertSetting(setting.Value, SettingOf(parsed, setting.Name), setting.Name);
                    }
                });
            }

            return;
        }

        Assert.That(result, Is.TypeOf<NetTestUsageError>(), "the command line is invalid");
        var error = (NetTestUsageError)result;
        Assert.That(NetTestUsageError.ExitCode, Is.EqualTo(2));
        if (vector.TryGetProperty("error", out var text))
        {
            Assert.Multiple(() =>
            {
                Assert.That(error.Message, Is.EqualTo(text.GetString()));
                Assert.That(error.FirstLine, Is.EqualTo("NetTest: " + text.GetString()));
            });
        }

        if (vector.TryGetProperty("error_prefix", out var prefix))
        {
            Assert.That(error.Message, Does.StartWith(prefix.GetString()!));
        }
    }

    [Test]
    public void TheKitIsPinnedAndEveryVectorOfItsSectionsIsAccountedFor()
    {
        var all = Vectors.EnumerateArray().ToList();
        var applicable = all.Count(NetTestKit.Applies);
        var skipped = all.Where(v => !NetTestKit.Applies(v)).ToList();
        TestContext.Out.WriteLine($"cli-vectors: {all.Count} vectors, {applicable} run, {skipped.Count} skipped by requires");
        foreach (var vector in skipped)
        {
            TestContext.Out.WriteLine(
                "  skipped " + vector.GetProperty("requires") + " " + vector.GetProperty("args"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(NetTestKit.Text("KIT_COMMIT").Trim(), Is.EqualTo("3869fdfa7fae9c881f42bf99e7ea836781ad8b60"));
            Assert.That(NetTestKit.Json("cli-vectors.json").GetProperty("spec_version").GetString(), Is.EqualTo("nettest/1"));

            // Only the vectors of a tool without a declared feature are skipped; the four features are declared.
            Assert.That(skipped.All(v => v.GetProperty("requires").EnumerateArray()
                .Any(r => r.GetString()!.StartsWith('!'))));
            Assert.That(applicable, Is.GreaterThan(80));
        });
    }

    [Test]
    public void ADashedValueIsTheValueOfTheOptionBeforeIt()
    {
        // The value is taken as it is, so the pre-scan for help skips it; a help flag elsewhere still wins.
        Assert.Multiple(() =>
        {
            Assert.That(Settings("p", ":7001", "-S", "100", "-n", "--help").Name, Is.EqualTo("--help"));
            Assert.That(Settings("p", ":7001", "-S", "100", "--name", "-h").Name, Is.EqualTo("-h"));
            Assert.That(Parse("c", "x", "--no-such-flag", "-h"), Is.TypeOf<NetTestHelpRequest>());
            Assert.That(Parse("x", "-help"), Is.TypeOf<NetTestHelpRequest>());
            Assert.That(Parse("p", ":7001", "-S", "100", "-n", "x", "--help"), Is.TypeOf<NetTestHelpRequest>());
        });
    }

    [Test]
    public void AnOptionTakesItsValueWithEqualsOrAsTheNextArgument()
    {
        var spaced = Settings(
            "p", "127.0.0.1:7001", "-S", "100", "--rate-limit", "*/2k", "--stat", "1m", "--name", "x", "--batch", "10",
            "--duration", "5s", "--warmup", "1s", "--event", "Quote", "--role", "STREAM_PUBLISHER", "--collector", "stream",
            "--metrics-port", "9100");
        var inline = Settings(
            "p", "127.0.0.1:7001", "-S", "100", "--rate-limit=*/2k", "--stat=1m", "--name=x", "--batch=10",
            "--duration=5s", "--warmup=1s", "--event=Quote", "--role=STREAM_PUBLISHER", "--collector=stream",
            "--metrics-port=9100");

        // The arguments differ in form by design, and the record compares its lists by reference: both are left out.
        Assert.Multiple(() =>
        {
            Assert.That(
                spaced with
                {
                    Arguments = inline.Arguments,
                    Properties = inline.Properties,
                    IsolateArguments = inline.IsolateArguments,
                },
                Is.EqualTo(inline));
            Assert.That(spaced.RateLimit, Is.EqualTo(2000));
        });
    }

    [Test]
    public void APropertyIsSplitAtTheFirstEqualsAndTheOrderOfTheTokensIsKept()
    {
        var settings = Settings(
            "p", ":7001", "-S", "100", "-Dsome.key=a=b", "-Xmx512m", "-Dsome.key=c", "-XX:+PrintGC", "-Dempty=");
        Assert.Multiple(() =>
        {
            Assert.That(
                settings.Properties,
                Is.EqualTo(new[]
                {
                    new KeyValuePair<string, string>("some.key", "a=b"),
                    new KeyValuePair<string, string>("some.key", "c"),
                    new KeyValuePair<string, string>("empty", string.Empty),
                }));
            Assert.That(settings.IsolateArguments, Is.EqualTo(new[] { "-Xmx512m", "-XX:+PrintGC" }));
            Assert.That(Rejected("p", ":7001", "-S", "100", "-Dnovalue").Message, Is.EqualTo("-D needs <key>=<value>: '-Dnovalue'"));
            Assert.That(Rejected("p", ":7001", "-S", "100", "-D=x").Message, Does.StartWith("-D needs <key>=<value>"));
        });
    }

    [Test]
    public void NanoTimeIsOnUnlessTheCommandLineTurnsItOff()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Settings("p", ":7001", "-S", "1").IsNanoTimeOn, Is.True);
            Assert.That(Settings("p", ":7001", "-S", "1", "-Ddxscheme.nanoTime=false").IsNanoTimeOn, Is.False);
            Assert.That(
                Settings("p", ":7001", "-S", "1", "-Ddxscheme.nanoTime=false", "-Ddxscheme.nanoTime=TRUE").IsNanoTimeOn,
                Is.True,
                "the last value wins, in any case");
        });
    }

    [Test]
    public void AnUnknownOptionIsRejectedByItsName()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Rejected("p", ":7001", "-S", "100", "--version").Message, Is.EqualTo("unknown flag --version"));
            Assert.That(Rejected("p", ":7001", "-S", "100", "--foo=bar").Message, Is.EqualTo("unknown flag --foo"));
            Assert.That(NetTestUsageError.ExitCode, Is.EqualTo(2));
        });
    }

    [Test]
    public void ARepeatedOptionTakesItsLastValue()
    {
        var settings = Settings("p", ":7001", "-S", "100", "-s", "1s", "--stat", "2s", "-n", "a", "-n", "b");
        Assert.Multiple(() =>
        {
            Assert.That(settings.PeriodMs, Is.EqualTo(2000));
            Assert.That(settings.Name, Is.EqualTo("b"));
        });
    }

    [Test]
    public void TheHelpTextHasTheSpecVersionAndNoParserOrIsolateIsNeeded()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exit = NetTestTool.Execute(new[] { "--help" }, stdout, stderr);
        var lines = stdout.ToString().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0));
            Assert.That(lines, Does.Contain("spec_version nettest/1"));
            Assert.That(stdout.ToString(), Does.StartWith("Usage: NetTest p|c <address> -S <symbols> [options]"));
            Assert.That(stderr.ToString(), Is.Empty);
        });
    }

    [Test]
    public void AUsageErrorExitsWith2AndTheFirstStderrLineIsPinned()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exit = NetTestTool.Execute(new[] { "p", ":7001", "-S", "100", "--foo" }, stdout, stderr);
        var first = stderr.ToString().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)[0];
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(first, Is.EqualTo("NetTest: unknown flag --foo"));
            Assert.That(stdout.ToString(), Is.Empty);
        });
    }

    [Test]
    public void NoArgumentsExitWith2AndPrintTheUsageToStderr()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exit = NetTestTool.Execute(Array.Empty<string>(), stdout, stderr);
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(2));
            Assert.That(stderr.ToString(), Does.StartWith("NetTest: ").And.Contain("spec_version nettest/1"));
            Assert.That(stdout.ToString(), Is.Empty);
        });
    }

    [Test]
    public void AValidRunIsNotImplementedYetAndFailsWith1()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exit = NetTestTool.Execute(new[] { "c", "127.0.0.1:7001", "-S", "10" }, stdout, stderr);
        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(stderr.ToString(), Does.StartWith("NetTest: "));
        });
    }

    [Test]
    public void TheToolIsListedWithTheOtherTools() =>
        Assert.That(DxFeed.Graal.Net.Tools.Tools.ListOfAvailableTools, Does.Contain("NetTest").IgnoreCase);
}

#endif
