// <copyright file="PoolVectorsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text.Json;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the xorshift draws, the table, the first events, the packed times and the Quote times against
/// <c>pool-vectors.json</c>.
/// </summary>
[TestFixture]
public class PoolVectorsTest
{
    private const long KitEpoch = 1_763_380_800_123_456_789;

    private static readonly JsonElement Kit = NetTestKit.Json("pool-vectors.json");

    private static IEnumerable<JsonElement> Instances =>
        Kit.GetProperty("instances").EnumerateArray();

    private static IEnumerable<TestCaseData> InstanceCases() =>
        Instances.Select(i => new TestCaseData(i).SetName("Instance" + i.GetProperty("instance").GetInt32()));

    private static IReadOnlyList<string> PoolSymbols(JsonElement instance) =>
        NetTestSymbols.Generate(instance.GetProperty("events").GetProperty("pool_size").GetInt32());

    [TestCaseSource(nameof(InstanceCases))]
    public void TheSeedTheInitialStateAndTheFirstDrawsEqualTheKit(JsonElement entry)
    {
        var instance = entry.GetProperty("instance").GetInt32();
        var seed = XorShift64Star.SeedOf(instance);
        var random = new XorShift64Star(seed);
        Assert.Multiple(() =>
        {
            Assert.That(seed, Is.EqualTo(NetTestKit.Hex(entry.GetProperty("seed"))));
            Assert.That(random.State, Is.EqualTo(NetTestKit.Hex(entry.GetProperty("initial_state"))));
            var i = 0;
            foreach (var draw in entry.GetProperty("first_draws").EnumerateArray())
            {
                Assert.That(random.Next(), Is.EqualTo(NetTestKit.Hex(draw)), "draw " + i++);
            }
        });
    }

    [Test]
    public void AStateOfZeroIsReplacedByTheMultiplier()
    {
        // seed * 0x9E3779B97F4A7C15 + 0x2545F4914F6CDD1D is 0 for this seed, which xorshift could not leave.
        var seed = unchecked((0UL - 0x2545F4914F6CDD1DUL) * ModInverse(0x9E3779B97F4A7C15UL));
        Assert.That(new XorShift64Star(seed).State, Is.EqualTo(0x2545F4914F6CDD1DUL));
    }

    [TestCaseSource(nameof(InstanceCases))]
    public void TheTableRowsEqualTheKitAndTheDrawsThatBuildThem(JsonElement entry)
    {
        var instance = entry.GetProperty("instance").GetInt32();
        var pool = new NetTestEventPool(NetTestEventKind.Trade, PoolSymbols(entry), instance);
        var draws = entry.GetProperty("first_draws").EnumerateArray().Select(NetTestKit.Hex).ToArray();
        Assert.Multiple(() =>
        {
            foreach (var row in entry.GetProperty("table_rows").EnumerateArray())
            {
                var index = row.GetProperty("row").GetInt32();
                Assert.That(pool.PriceAt(index), Is.EqualTo(row.GetProperty("price").GetDouble()), "price of " + index);
                Assert.That(pool.SizeAt(index), Is.EqualTo(row.GetProperty("size").GetDouble()), "size of " + index);
            }

            // The first rows come from the first draws: the price from the first of a row's two draws, then the size.
            for (var row = 0; row < 4; row++)
            {
                Assert.That(pool.PriceAt(row), Is.EqualTo((100 + (draws[2 * row] % 100_000)) / 100.0));
                Assert.That(pool.SizeAt(row), Is.EqualTo(1 + (draws[(2 * row) + 1] % 1000)));
            }
        });
    }

    [TestCaseSource(nameof(InstanceCases))]
    public void TheFirstBatchEqualsTheKitWithAndWithoutReuse(JsonElement entry)
    {
        var instance = entry.GetProperty("instance").GetInt32();
        var symbols = PoolSymbols(entry);
        var expected = entry.GetProperty("events").GetProperty("first_events").EnumerateArray().ToArray();
        foreach (var reuse in new[] { false, true })
        {
            foreach (var kind in new[] { NetTestEventKind.Trade, NetTestEventKind.TimeAndSale })
            {
                var pool = new NetTestEventPool(kind, symbols, instance);
                var batch = new IEventType[expected.Length];
                pool.Fill(batch, expected.Length, reuse, KitEpoch);

                // A symbol drawn twice shows the later stamp with reuse, so it is compared without its stamp.
                var indexes = expected.Select(e => e.GetProperty("symbol_index").GetInt32()).ToArray();
                Assert.Multiple(() =>
                {
                    for (var i = 0; i < expected.Length; i++)
                    {
                        var want = expected[i];
                        var index = indexes[i];
                        var (symbol, packed, nanoPart, price, size) = batch[i] switch
                        {
                            Trade t => (t.EventSymbol, t.TimeSequence, t.TimeNanoPart, t.Price, t.Size),
                            TimeAndSale s => (s.EventSymbol, s.Index, s.TimeNanoPart, s.Price, s.Size),
                            var other => throw new AssertionException("Unexpected " + other),
                        };
                        var label = $"{kind} reuse={reuse} event {i} of instance {instance}";
                        Assert.That(symbol, Is.EqualTo(symbols[index]), label);
                        Assert.That(nanoPart, Is.EqualTo(456_789), label);
                        if (!(reuse && indexes.Count(x => x == index) > 1))
                        {
                            Assert.That(packed, Is.EqualTo(NetTestEventPool.PackTimeSequence(KitEpoch, i)), label);
                            Assert.That(price, Is.EqualTo(want.GetProperty("price").GetDouble()), label);
                            Assert.That(size, Is.EqualTo(want.GetProperty("size").GetDouble()), label);
                        }
                    }
                });
            }
        }
    }

    [TestCaseSource(nameof(InstanceCases))]
    public void TheDrawOfEachEventPicksItsSymbolAndRow(JsonElement entry)
    {
        var instance = entry.GetProperty("instance").GetInt32();
        var random = new XorShift64Star(XorShift64Star.SeedOf(instance));

        // The 1024 rows take 2048 draws; each event of a batch takes one more.
        for (var i = 0; i < 2 * NetTestEventPool.TableSize; i++)
        {
            random.Next();
        }

        var poolSize = entry.GetProperty("events").GetProperty("pool_size").GetInt32();
        Assert.Multiple(() =>
        {
            foreach (var e in entry.GetProperty("events").GetProperty("first_events").EnumerateArray())
            {
                var draw = random.Next();
                Assert.That(draw, Is.EqualTo(NetTestKit.Hex(e.GetProperty("draw"))));
                Assert.That((int)((draw >> 32) % (ulong)poolSize), Is.EqualTo(e.GetProperty("symbol_index").GetInt32()));
                Assert.That((int)((draw >> 8) % 1024), Is.EqualTo(e.GetProperty("row").GetInt32()));
            }
        });
    }

    [TestCaseSource(nameof(InstanceCases))]
    public void TheFirstQuotesTakeTheAskFromTheNextRow(JsonElement entry)
    {
        var instance = entry.GetProperty("instance").GetInt32();
        var symbols = PoolSymbols(entry);
        var expected = entry.GetProperty("events").GetProperty("first_quotes").EnumerateArray().ToArray();
        var indexes = expected.Select(e => e.GetProperty("symbol_index").GetInt32()).ToArray();
        foreach (var reuse in new[] { false, true })
        {
            var pool = new NetTestEventPool(NetTestEventKind.Quote, symbols, instance);
            var batch = new IEventType[expected.Length];
            pool.Fill(batch, expected.Length, reuse, KitEpoch);
            Assert.Multiple(() =>
            {
                for (var i = 0; i < expected.Length; i++)
                {
                    var quote = (Quote)batch[i];
                    var want = expected[i];
                    var label = $"reuse={reuse} quote {i} of instance {instance}";
                    Assert.That(quote.EventSymbol, Is.EqualTo(symbols[indexes[i]]), label);
                    Assert.That(want.GetProperty("ask_row").GetInt32(), Is.EqualTo((want.GetProperty("row").GetInt32() + 1) % 1024));
                    Assert.That(quote.TimeNanoPart, Is.EqualTo(456_789), label);
                    Assert.That(quote.BidTime, Is.EqualTo(1_763_380_800_123), label);
                    Assert.That(quote.AskTime, Is.EqualTo(1_763_380_800_123), label);
                    if (!(reuse && indexes.Count(x => x == indexes[i]) > 1))
                    {
                        Assert.That(quote.Sequence, Is.EqualTo(i), label);
                        Assert.That(quote.BidPrice, Is.EqualTo(want.GetProperty("bid_price").GetDouble()), label);
                        Assert.That(quote.BidSize, Is.EqualTo(want.GetProperty("bid_size").GetDouble()), label);
                        Assert.That(quote.AskPrice, Is.EqualTo(want.GetProperty("ask_price").GetDouble()), label);
                        Assert.That(quote.AskSize, Is.EqualTo(want.GetProperty("ask_size").GetDouble()), label);
                    }
                }
            });
        }
    }

    [Test]
    public void ThePackedTimesEqualTheKit()
    {
        Assert.Multiple(() =>
        {
            foreach (var entry in Kit.GetProperty("pack_time_sequence").EnumerateArray())
            {
                var epoch = entry.GetProperty("epoch_ns").GetInt64();
                var sequence = entry.GetProperty("sequence").GetInt32();
                Assert.That(
                    (ulong)NetTestEventPool.PackTimeSequence(epoch, sequence),
                    Is.EqualTo(NetTestKit.Hex(entry.GetProperty("packed"))),
                    "epoch " + epoch);
                Assert.That(epoch / 1_000_000, Is.EqualTo(entry.GetProperty("time_ms").GetInt64()));
                Assert.That(epoch % 1_000_000, Is.EqualTo(entry.GetProperty("nano_part").GetInt64()));
            }
        });
    }

    [Test]
    public void AQuoteIsStampedAndReceivedAsTheKitSays()
    {
        Assert.Multiple(() =>
        {
            foreach (var entry in Kit.GetProperty("quote_time").EnumerateArray())
            {
                var epoch = entry.GetProperty("epoch_ns").GetInt64();
                var sequence = entry.GetProperty("sequence").GetInt32();
                var packed = (int)NetTestKit.Hex(entry.GetProperty("time_millis_sequence"));
                var label = "epoch " + epoch;

                Assert.That(NetTestEventPool.PackMillisSequence(epoch, sequence), Is.EqualTo(packed), label);
                Assert.That(epoch / 1_000_000, Is.EqualTo(entry.GetProperty("bid_time").GetInt64()), label);

                // The published Quote: the pool stamps the sequence and both times, and the packed field follows.
                var pool = new NetTestEventPool(NetTestEventKind.Quote, new[] { "A" }, 1);
                var batch = new IEventType[1];
                SetSequence(pool, sequence);
                pool.Fill(batch, 1, true, epoch);
                var sent = (Quote)batch[0];
                Assert.That(sent.TimeMillisSequence, Is.EqualTo(packed), label);
                Assert.That(sent.BidTime, Is.EqualTo(entry.GetProperty("bid_time").GetInt64()), label);
                Assert.That(sent.AskTime, Is.EqualTo(entry.GetProperty("ask_time").GetInt64()), label);

                // The received Quote: the times in seconds and the packed field; its time is the consumer's time.
                var received = new Quote("A")
                {
                    BidTime = entry.GetProperty("received_bid_time").GetInt64(),
                    AskTime = entry.GetProperty("received_ask_time").GetInt64(),
                    TimeMillisSequence = packed,
                };
                Assert.That(received.Time, Is.EqualTo(entry.GetProperty("received_time_ms").GetInt64()), label);
            }
        });
    }

    [Test]
    public void ThePoolEventsAreCreatedAtTheirFirstDrawAndKeepTheDefaultsOfTheOtherFields()
    {
        var symbols = NetTestSymbols.Generate(1000);
        var pool = new NetTestEventPool(NetTestEventKind.Trade, symbols, 1);
        Assert.That(pool.CreatedEvents, Is.EqualTo(0), "nothing is created with the pool");

        var batch = new IEventType[10];
        pool.Fill(batch, 10, true, KitEpoch);
        var distinct = batch.Select(e => ((Trade)e).EventSymbol).Distinct().Count();
        Assert.Multiple(() =>
        {
            Assert.That(pool.CreatedEvents, Is.EqualTo(distinct));
            Assert.That(batch.Cast<Trade>().All(t => double.IsNaN(t.Change) && double.IsNaN(t.DayVolume)), Is.True);
        });

        // Without reuse the pool keeps nothing: every event is a new copy.
        var copying = new NetTestEventPool(NetTestEventKind.Trade, symbols, 1);
        var first = new IEventType[10];
        var second = new IEventType[10];
        copying.Fill(first, 10, false, KitEpoch);
        copying.Fill(second, 10, false, KitEpoch);
        Assert.Multiple(() =>
        {
            Assert.That(copying.CreatedEvents, Is.EqualTo(0));
            Assert.That(first.Intersect(second).Any(), Is.False);
        });

        var sale = new IEventType[1];
        new NetTestEventPool(NetTestEventKind.TimeAndSale, symbols, 1).Fill(sale, 1, false, KitEpoch);
        var quote = new IEventType[1];
        new NetTestEventPool(NetTestEventKind.Quote, symbols, 1).Fill(quote, 1, false, KitEpoch);
        Assert.Multiple(() =>
        {
            Assert.That(double.IsNaN(((TimeAndSale)sale[0]).BidPrice), Is.True);
            Assert.That(double.IsNaN(((TimeAndSale)sale[0]).AskPrice), Is.True);
            Assert.That(quote[0], Is.TypeOf<Quote>());
        });
    }

    [Test]
    public void TheSequenceOfAnInstanceWrapsAt2To22()
    {
        var pool = new NetTestEventPool(NetTestEventKind.Trade, new[] { "A" }, 1);
        var batch = new IEventType[1000];
        var total = 0L;
        var checkedAtWrap = false;
        while (total < (1 << 22) + 5000)
        {
            pool.Fill(batch, batch.Length, true, KitEpoch);
            total += batch.Length;

            // The only pool event is stamped in place, so it holds the sequence of the last event drawn.
            var last = (Trade)batch[batch.Length - 1];
            Assert.That(
                last.TimeSequence & NetTestEventPool.SequenceMask,
                Is.EqualTo((total - 1) & NetTestEventPool.SequenceMask));
            checkedAtWrap |= total > 1 << 22;
        }

        Assert.That(checkedAtWrap, Is.True);
    }

    /// <summary>
    /// Moves the sequence of the pool to a value by filling and discarding events; the sequence is not settable.
    /// </summary>
    private static void SetSequence(NetTestEventPool pool, int sequence)
    {
        var scratch = new IEventType[1];
        for (var i = 0; i < sequence; i++)
        {
            pool.Fill(scratch, 1, true, 0);
        }
    }

    private static ulong ModInverse(ulong odd)
    {
        // Newton's iteration doubles the correct low bits each step; an odd number is its own inverse mod 8.
        var x = odd;
        for (var i = 0; i < 6; i++)
        {
            x = unchecked(x * (2 - (odd * x)));
        }

        return x;
    }
}

#endif
