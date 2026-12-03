// <copyright file="XorShift64Star.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The xorshift64* generator of the event pool of a NetTest instance. All arithmetic is unsigned 64-bit with
/// wrap-around, so every tool draws the same numbers.
/// </summary>
public sealed class XorShift64Star
{
    private const ulong SeedStep = 0x9E3779B97F4A7C15UL;
    private const ulong Multiplier = 0x2545F4914F6CDD1DUL;

    /// <summary>
    /// Initializes a new instance of the <see cref="XorShift64Star"/> class.
    /// </summary>
    /// <param name="seed">The seed of the instance, see <see cref="SeedOf"/>.</param>
    public XorShift64Star(ulong seed)
    {
        // The state must not be 0: xorshift would stay at 0 forever.
        var state = unchecked((seed * SeedStep) + Multiplier);
        State = state == 0 ? Multiplier : state;
    }

    /// <summary>
    /// Gets the current state of the generator.
    /// </summary>
    public ulong State { get; private set; }

    /// <summary>
    /// Gets the seed of an instance: <c>0x9E3779B97F4A7C15 * instance</c>, instances counted from 1.
    /// </summary>
    /// <param name="instance">The number of the instance, from 1.</param>
    /// <returns>The seed.</returns>
    public static ulong SeedOf(int instance) =>
        unchecked(SeedStep * (ulong)instance);

    /// <summary>
    /// Draws the next number.
    /// </summary>
    /// <returns>The number.</returns>
    public ulong Next()
    {
        var s = State;
        s ^= s >> 12;
        s ^= s << 25;
        s ^= s >> 27;
        State = s;
        return unchecked(s * Multiplier);
    }
}
