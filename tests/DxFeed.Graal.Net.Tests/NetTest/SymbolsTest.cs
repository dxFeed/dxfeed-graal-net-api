// <copyright file="SymbolsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NET10_0_OR_GREATER

using System.Text;
using System.Text.Json;
using DxFeed.Graal.Net.Tools.NetTest;

namespace DxFeed.Graal.Net.Tests.NetTest;

/// <summary>
/// Checks the generated symbols against <c>symbols-generated-10.txt</c> and <c>symbols-generated-vectors.json</c>.
/// </summary>
[TestFixture]
public class SymbolsTest
{
    private static readonly JsonElement Cases = NetTestKit.Json("symbols-generated-vectors.json").GetProperty("cases");

    private static IEnumerable<TestCaseData> TotalCases() =>
        Cases.EnumerateArray().Select(c => new TestCaseData(c).SetName("Total" + c.GetProperty("total").GetInt32()));

    [Test]
    public void TheFirstTenSymbolsEqualTheKitList()
    {
        var expected = NetTestKit.Text("symbols-generated-10.txt")
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        Assert.That(NetTestSymbols.Generate(10), Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(TotalCases))]
    public void TheSamplesTheDrawsAndTheHashEqualTheKit(JsonElement entry)
    {
        var total = entry.GetProperty("total").GetInt32();
        var symbols = NetTestSymbols.Generate(total, out var draws);
        Assert.Multiple(() =>
        {
            Assert.That(symbols, Has.Count.EqualTo(total));
            Assert.That(symbols.Distinct().Count(), Is.EqualTo(total), "the symbols are distinct");
            Assert.That(draws, Is.EqualTo(entry.GetProperty("draws").GetInt64()));
            foreach (var sample in entry.GetProperty("samples").EnumerateArray())
            {
                Assert.That(
                    symbols[sample.GetProperty("index").GetInt32()],
                    Is.EqualTo(sample.GetProperty("symbol").GetString()));
            }

            Assert.That(Fnv1a64(symbols), Is.EqualTo(NetTestKit.Hex(entry.GetProperty("fnv1a64"))));
        });
    }

    [Test]
    public void TheSymbolsOfASmallerTotalAreTheFirstOnesOfALargerTotal()
    {
        var small = NetTestSymbols.Generate(1000);
        var large = NetTestSymbols.Generate(5000);
        Assert.That(large.Take(1000), Is.EqualTo(small));
    }

    [Test]
    public void TheInstancesOfAConsumerSliceTheSetOncePerSymbol()
    {
        var symbols = NetTestSymbols.Generate(103);
        var slices = Enumerable.Range(1, 4).Select(i => NetTestSymbols.Slice(symbols, i, 4)).ToArray();
        Assert.Multiple(() =>
        {
            // Instance i of C takes the symbols with the index j where j % C == i - 1.
            Assert.That(slices[0].Take(3), Is.EqualTo(new[] { symbols[0], symbols[4], symbols[8] }));
            Assert.That(slices[3].Take(2), Is.EqualTo(new[] { symbols[3], symbols[7] }));
            Assert.That(slices.Sum(s => s.Count), Is.EqualTo(103));
            Assert.That(slices.SelectMany(s => s).Distinct().Count(), Is.EqualTo(103));
            Assert.That(NetTestSymbols.Slice(symbols, 1, 1), Is.EqualTo(symbols));
        });
    }

    /// <summary>
    /// The 64-bit FNV-1a hash of the ASCII bytes of the symbols, each followed by a line feed.
    /// </summary>
    private static ulong Fnv1a64(IEnumerable<string> symbols)
    {
        var hash = 0xCBF29CE484222325UL;
        foreach (var symbol in symbols)
        {
            foreach (var b in Encoding.ASCII.GetBytes(symbol + "\n"))
            {
                hash ^= b;
                hash = unchecked(hash * 0x100000001B3UL);
            }
        }

        return hash;
    }
}

#endif
