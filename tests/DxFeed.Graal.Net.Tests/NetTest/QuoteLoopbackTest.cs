// <copyright file="QuoteLoopbackTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0 // Real loopback runs take seconds each: once per test matrix is enough.

using System.Text.Json;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Runs the producer and the consumer of the tool with <c>--event Quote</c> in this process, over a loopback
/// connection.
/// </summary>
[TestFixture]
public class QuoteLoopbackTest : LoopbackTestBase
{
    [Test]
    public void QuotesGoFromTheProducerToTheConsumerWithoutLoss()
    {
        var (produced, consumer) = AssertLoopback("Quote", Array.Empty<string>());
        Assert.Multiple(() =>
        {
            Assert.That(Config(produced).GetProperty("event").GetString(), Is.EqualTo("Quote"));
            Assert.That(Config(consumer).GetProperty("event").GetString(), Is.EqualTo("Quote"));

            // The time of a Quote is decoded from its bid and ask times and the milliseconds of its sequence field: a
            // wrong decoding gives a lag of seconds (the times travel in seconds) or a negative one.
            var lag = consumer.Summary!.Value.GetProperty("e2e_lag");
            Assert.That(lag.GetProperty("max_ns").GetInt64(), Is.LessThan(5_000_000_000L), "the lag of a Quote");
            Assert.That(lag.GetProperty("negative").GetInt64(), Is.LessThan(lag.GetProperty("count").GetInt64() / 100));
        });
    }

    [Test]
    public void QuotesGoThroughTheStreamContractWithoutLoss()
    {
        var (_, consumer) = AssertLoopback("Quote", new[] { "-c", "stream" }, new[] { "-c", "stream" });
        Assert.That(Config(consumer).GetProperty("collector").GetString(), Is.EqualTo("stream"));
    }

    private static JsonElement Config(Outcome run) =>
        run.Summary!.Value.GetProperty("config");
}

#endif
