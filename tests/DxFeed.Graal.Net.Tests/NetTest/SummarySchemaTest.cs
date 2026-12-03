// <copyright file="SummarySchemaTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;
using System.Text.Json.Nodes;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the hand-written schema validator on the summary schema of the kit: a valid summary passes, and each kind
/// of violation that the validator supports is found. The summary of a run is checked with it once the run exists.
/// </summary>
[TestFixture]
public class SummarySchemaTest
{
    private static readonly JsonElement Schema = NetTestKit.Json("nettest-summary.schema.json");

    private static string ValidSummaryText() =>
        @"{
          'schema': 'nettest-summary/1', 'spec_version': 'nettest/1',
          'tool': {'implementation': 'net-api', 'name': 'NetTest', 'version': '3.1.0', 'sdk_version': '3.19.0',
                   'qd_version': '3.357', 'build': {'vendor': null, 'march': null, 'gc': null}},
          'side': 'consumer', 'name': 'bench', 'args': ['c', '127.0.0.1:7002', '-S', '100'],
          'config': {'address': '127.0.0.1:7002', 'symbols': 100, 'symbols_source': 'generated', 'instances': 1,
                     'rate_limit': null, 'batch': null, 'event': 'Trade', 'collector': 'stream',
                     'role': 'STREAM_FEED', 'reuse': null, 'reuse_effective': null, 'conflated': false,
                     'period_ms': 10000, 'warmup_ms': 30000, 'duration_ms': 420000, 'nano_time': true,
                     'isolate_arguments': [], 'delivery': 'poll'},
          'start_epoch_ns': 1763380800000000000, 'end_epoch_ns': 1763381220000000000,
          'status': 'ok', 'exit_code': 0, 'error': null, 'records': 210000000, 'rate': 500000,
          'time_source': 'actual', 'time_resolution': 'ns',
          'intervals': [{'start_epoch_ms': 1763380800000, 'end_epoch_ms': 1763380810000, 'phase': 'warmup',
                         'records': 5000000, 'rate': 500000, 'lag_mean_ns': 412000, 'lag_p50_ns': 380000,
                         'lag_p99_ns': 1200000, 'lag_max_ns': 3400000, 'publish_ns_per_event': null,
                         'slip_max_ns': null, 'slip_end_ns': null, 'connections': 1}],
          'e2e_lag': {'count': 195000000, 'negative': 0, 'p50_ns': 381000, 'p90_ns': 560000, 'p99_ns': 1180000,
                      'p999_ns': 2900000, 'p9999_ns': 5100000, 'max_ns': 9800000, 'mean_ns': 405000,
                      'histogram': {'lowest': 1, 'highest': 3600000000000, 'digits': 3}},
          'publish_call': null, 'schedule_slip': null, 'symbols_seen': 100,
          'runtime': {'heap_used_mb': 310, 'heap_committed_mb': 1024, 'gc_count': 41, 'gc_time_ms': 380,
                      'cpu_percent_mean': 87, 'cpu_ns': 348000000000},
          'connectors': [{'address': '127.0.0.1:7002',
                          'v1': {'read_bytes': 0, 'written_bytes': 0, 'read_data_records': 0,
                                 'written_data_records': 0, 'active_connections': 1, 'closed_connections': 0},
                          'v2': {'read_sub_records': 0, 'written_sub_records': 100000, 'data_read_lag_us': 0,
                                 'data_write_lag_us': 0, 'read_rtt_us': 0, 'write_rtt_us': 0}}]
        }".Replace('\'', '"');

    private static IReadOnlyList<string> Validate(Action<JsonObject> mutate)
    {
        var node = JsonNode.Parse(ValidSummaryText())!.AsObject();
        mutate(node);
        return JsonSchemaValidator.Validate(Schema, JsonElement.Parse(node.ToJsonString()));
    }

    [Test]
    public void AValidSummaryPasses() =>
        Assert.That(Validate(_ => { }), Is.Empty);

    [Test]
    public void ARequiredPropertyThatIsMissingIsFound() =>
        Assert.That(Validate(s => s.Remove("records")), Has.Some.Contain("'records' is missing"));

    [Test]
    public void ANestedRequiredPropertyThatIsMissingIsFound() =>
        Assert.That(
            Validate(s => s["tool"]!["build"]!.AsObject().Remove("gc")),
            Has.Some.Contain("$.tool.build").And.Some.Contain("'gc' is missing"));

    [Test]
    public void AnExtraPropertyIsFoundWhereTheSchemaIsClosed() =>
        Assert.That(Validate(s => s["config"]!["extra"] = 1), Has.Some.Contain("'extra' is not allowed"));

    [Test]
    public void AWrongTypeIsFound() =>
        Assert.That(Validate(s => s["records"] = "many"), Has.Some.Contain("$.records"));

    [Test]
    public void ANullWhereTheTypeAllowsItPassesAndWhereItDoesNotIsFound()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Validate(s => s["config"]!["warmup_ms"] = null), Is.Empty);
            Assert.That(Validate(s => s["config"]!["conflated"] = null), Has.Some.Contain("$.config.conflated"));
        });
    }

    [Test]
    public void AnIntegerMustBeIntegral() =>
        Assert.That(Validate(s => s["rate"] = 1.5), Has.Some.Contain("$.rate"));

    [Test]
    public void ADisallowedEnumValueIsFound() =>
        Assert.That(Validate(s => s["status"] = "done"), Has.Some.Contain("$.status"));

    [Test]
    public void AWrongConstIsFound() =>
        Assert.That(Validate(s => s["e2e_lag"]!["histogram"]!["digits"] = 4), Has.Some.Contain("$.e2e_lag.histogram.digits"));

    [Test]
    public void AValueBelowTheMinimumOrAboveTheMaximumIsFound()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Validate(s => s["config"]!["symbols"] = 0), Has.Some.Contain("is below"));
            Assert.That(Validate(s => s["config"]!["symbols"] = 100_000_001), Has.Some.Contain("is above"));
        });
    }

    [Test]
    public void AnItemOfAnArrayIsChecked() =>
        Assert.That(Validate(s => s["args"]!.AsArray().Add(5)), Has.Some.Contain("$.args[4]"));

    [Test]
    public void AnEmptyNameIsTooShort() =>
        Assert.That(Validate(s => s["name"] = string.Empty), Has.Some.Contain("shorter"));

    [Test]
    public void AKeywordOutsideTheSupportedSubsetIsReported()
    {
        var schema = JsonElement.Parse("{\"oneOf\": [{\"type\": \"string\"}]}");
        var errors = JsonSchemaValidator.Validate(schema, JsonElement.Parse("\"x\""));
        Assert.That(errors, Has.Some.Contain("'oneOf' is not supported"));
    }
}

#endif
