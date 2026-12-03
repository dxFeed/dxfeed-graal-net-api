// <copyright file="NetTestSymbols.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The generated symbols of NetTest: those of QD NetTest, drawn from <c>java.util.Random</c> as its Javadoc
/// specifies it, in the order of their first appearance.
/// </summary>
public static class NetTestSymbols
{
    private const long SymbolSeed = 1_416_948_710_541_751;
    private const ulong RandomMultiplier = 0x5DEECE66DUL;
    private const ulong RandomAddend = 0xBUL;
    private const ulong RandomMask = (1UL << 48) - 1;

    /// <summary>
    /// Generates the first <paramref name="total"/> distinct symbols.
    /// </summary>
    /// <param name="total">The number of symbols.</param>
    /// <returns>The symbols in the order of their first appearance.</returns>
    public static IReadOnlyList<string> Generate(int total) =>
        Generate(total, out _);

    /// <summary>
    /// Generates the first <paramref name="total"/> distinct symbols.
    /// </summary>
    /// <param name="total">The number of symbols.</param>
    /// <param name="draws">The number of symbols drawn, duplicates included, until <paramref name="total"/> appeared.</param>
    /// <returns>The symbols in the order of their first appearance.</returns>
    public static IReadOnlyList<string> Generate(int total, out long draws)
    {
        draws = 0;
        var symbols = new List<string>(Math.Min(total, 1 << 20));
        var seen = new HashSet<string>(Math.Min(total, 1 << 20), StringComparer.Ordinal);
        var random = new JavaRandom(SymbolSeed);
        while (symbols.Count < total)
        {
            var symbol = NextSymbol(random);
            draws++;
            if (seen.Add(symbol))
            {
                symbols.Add(symbol);
            }
        }

        return symbols;
    }

    /// <summary>
    /// Takes the symbols of one consumer instance: instance <c>i</c> (from 1) of <c>C</c> takes the symbols with the
    /// index <c>j</c> (from 0) where <c>j % C == i - 1</c>, so the instances together take each symbol once.
    /// </summary>
    /// <param name="symbols">The whole set.</param>
    /// <param name="instance">The number of the instance, from 1.</param>
    /// <param name="instances">The number of instances.</param>
    /// <returns>The slice of the instance.</returns>
    public static IReadOnlyList<string> Slice(IReadOnlyList<string> symbols, int instance, int instances)
    {
        var slice = new List<string>((symbols.Count / instances) + 1);
        for (var j = instance - 1; j < symbols.Count; j += instances)
        {
            slice.Add(symbols[j]);
        }

        return slice;
    }

    private static string NextSymbol(JavaRandom random)
    {
        // The two draws of the length are made in this order.
        var length = random.NextInt(3);
        length += random.NextInt(4) + 1;
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = random.NextInt(50) == 0
                ? (char)('0' + random.NextInt(10))
                : (char)('A' + random.NextInt(26));
        }

        return new string(chars);
    }

    private sealed class JavaRandom
    {
        private ulong _seed;

        public JavaRandom(long seed) =>
            _seed = ((ulong)seed ^ RandomMultiplier) & RandomMask;

        public int NextInt(int bound)
        {
            var draw = Next(31);
            var mask = bound - 1;
            if ((bound & mask) == 0)
            {
                return (int)(((long)bound * draw) >> 31);
            }

            while (true)
            {
                var value = draw % bound;

                // Rejects the draws of the incomplete last block: the sum overflows a signed 32-bit integer.
                if (unchecked(draw - value + mask) >= 0)
                {
                    return value;
                }

                draw = Next(31);
            }
        }

        private int Next(int bits)
        {
            _seed = unchecked((_seed * RandomMultiplier) + RandomAddend) & RandomMask;
            return (int)(_seed >> (48 - bits));
        }
    }
}
