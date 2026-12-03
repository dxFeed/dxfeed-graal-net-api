// <copyright file="SummaryTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the summary file: its schema, the replacing of the file and the errors of the path.
/// </summary>
[TestFixture]
public class SummaryTest
{
    private static readonly JsonElement Schema = NetTestKit.Json("nettest-summary.schema.json");

    private string _directory = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "nettest-summary-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_directory, true);
        }
        catch (IOException)
        {
            // A leftover of a test in the temporary directory.
        }
    }

    [Test]
    public void ASummaryOfAFailedRunWithoutDataMatchesTheSchemaAndKeepsTheAbsentValuesNull()
    {
        var settings = Settings("c", "127.0.0.1:1", "-S", "10");
        var result = new NetTestRunResult
        {
            Status = NetTestStatus.Error,
            Error = "the failure",
            Report = new NetTestRunReport { StartEpochNanos = 1_000_000_000, EndEpochNanos = 2_000_000_000 },
        };
        var bytes = NetTestSummary.Format(settings, new NetTestToolInfo(null, null, null, null, null), result);
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(JsonSchemaValidator.Validate(Schema, root), Is.Empty);
            Assert.That(root.GetProperty("status").GetString(), Is.EqualTo("error"));
            Assert.That(root.GetProperty("exit_code").GetInt32(), Is.EqualTo(1));
            Assert.That(root.GetProperty("error").GetString(), Is.EqualTo("the failure"));
            Assert.That(root.GetProperty("tool").GetProperty("sdk_version").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                root.GetProperty("tool").GetProperty("build").GetProperty("gc").ValueKind,
                Is.EqualTo(JsonValueKind.Null));
            Assert.That(root.GetProperty("connectors").GetArrayLength(), Is.EqualTo(0));
        });
    }

    [Test]
    public void TheWriteReplacesAnExistingFileAndLeavesNoTemporaryFile()
    {
        var file = Path.Combine(_directory, "summary.json");
        File.WriteAllText(file, "old");
        Assert.Multiple(() =>
        {
            Assert.That(NetTestSummary.Write(file, System.Text.Encoding.UTF8.GetBytes("new")), Is.Null);
            Assert.That(File.ReadAllText(file), Is.EqualTo("new"));
            Assert.That(File.Exists(file + ".tmp"), Is.False);
        });
    }

    [Test]
    public void ASummaryPathInAMissingDirectoryIsAUsageError()
    {
        var path = Path.Combine("no-such-dir-nettest-kit", "summary.json");
        var stderr = new StringWriter();
        var code = NetTestTool.Execute(
            new[] { "c", "127.0.0.1:7001", "-S", "100", "--summary", path },
            new StringWriter(),
            stderr);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(2));
            Assert.That(stderr.ToString(), Does.Contain($"--summary cannot write to the directory of '{path}'"));
        });
    }

    [Test]
    public void ATargetThatCannotBeReplacedIsAFailureOfTheRunWithTheExitCode1()
    {
        // The parser refuses a directory as the path, so the settings come from a parser that accepts any path; a
        // directory is a target that a rename cannot replace on every platform.
        var target = Path.Combine(_directory, "target");
        Directory.CreateDirectory(target);
        var settings = Settings(
            "p",
            $":{TestNetwork.GetFreePort()}",
            "-S",
            "10",
            "--duration",
            "500ms",
            "--summary",
            target);
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        using var stop = new NetTestStop();
        var code = NetTestRun.Execute(settings, stop, stdout, stderr, NetTestClock.Instance);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(1));
            Assert.That(stderr.ToString(), Does.Contain($"NetTest: cannot write the summary file '{target}'"));
            Assert.That(Directory.Exists(target), Is.True);
            Assert.That(File.Exists(target + ".tmp"), Is.False);
        });
    }

    private static NetTestSettings Settings(params string[] args)
    {
        var result = new NetTestParser(_ => true).Parse(args);
        Assert.That(result, Is.TypeOf<NetTestRunRequest>(), result.ToString());
        return ((NetTestRunRequest)result).Settings;
    }
}

#endif
