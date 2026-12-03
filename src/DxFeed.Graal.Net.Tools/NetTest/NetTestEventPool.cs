// <copyright file="NetTestEventPool.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The event pool of one publisher instance: one event per symbol of the whole symbol set, a table of prices and
/// sizes, and the fill of a batch that stamps the time, the sequence, the price and the size. The algorithm is the
/// one of the specification (<c>nettest/1</c>, "Events and pools"), so that every tool puts the same payload on the
/// wire.
/// </summary>
/// <remarks>Not thread-safe: an instance has one generator thread.</remarks>
public sealed class NetTestEventPool
{
    /// <summary>
    /// The number of rows of the table of prices and sizes.
    /// </summary>
    public const int TableSize = 1024;

    /// <summary>
    /// The mask of the 22-bit sequence.
    /// </summary>
    public const int SequenceMask = (1 << 22) - 1;

    private const long NanosPerMilli = 1_000_000;
    private const long NanosPerSecond = 1_000_000_000;

    private readonly NetTestEventKind _kind;
    private readonly IReadOnlyList<string> _symbols;
    private readonly IEventType?[] _events;
    private readonly double[] _prices = new double[TableSize];
    private readonly double[] _sizes = new double[TableSize];
    private readonly XorShift64Star _random;
    private uint _sequence;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestEventPool"/> class. The pool events are created at their
    /// first draw, not here, so that a large symbol set does not allocate events that are never drawn.
    /// </summary>
    /// <param name="kind">The event type.</param>
    /// <param name="symbols">The symbols of the whole set; the pool does not slice them.</param>
    /// <param name="instance">The number of the instance, from 1.</param>
    public NetTestEventPool(NetTestEventKind kind, IReadOnlyList<string> symbols, int instance)
    {
        _kind = kind;
        _symbols = symbols;
        _events = new IEventType?[symbols.Count];
        _random = new XorShift64Star(XorShift64Star.SeedOf(instance));

        // Prices of 1.00 to 1000.99 and whole sizes of 1 to 1000, two draws per row: the price, then the size.
        for (var row = 0; row < TableSize; row++)
        {
            _prices[row] = (100UL + (_random.Next() % 100_000UL)) / 100.0;
            _sizes[row] = 1 + (_random.Next() % 1000UL);
        }
    }

    /// <summary>
    /// Gets the number of symbols of the pool.
    /// </summary>
    public int Count =>
        _symbols.Count;

    /// <summary>
    /// Gets the number of pool events created so far.
    /// </summary>
    public int CreatedEvents { get; private set; }

    /// <summary>
    /// Packs the time and the sequence into the time-and-sequence field of a Trade or the index of a TimeAndSale: the
    /// seconds in bits 32 to 63, the milliseconds in bits 22 to 31 and the sequence in bits 0 to 21.
    /// </summary>
    /// <param name="epochNanos">The time in nanoseconds since the epoch.</param>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The packed field.</returns>
    public static long PackTimeSequence(long epochNanos, int sequence)
    {
        var seconds = epochNanos / NanosPerSecond;
        var millis = epochNanos / NanosPerMilli % 1000;
        return unchecked((long)(((ulong)(uint)seconds << 32) | ((ulong)(uint)millis << 22) | (uint)(sequence & SequenceMask)));
    }

    /// <summary>
    /// Packs the milliseconds within the second and the sequence into the 32-bit time-and-sequence field of a Quote.
    /// </summary>
    /// <param name="epochNanos">The time in nanoseconds since the epoch.</param>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The packed field.</returns>
    public static int PackMillisSequence(long epochNanos, int sequence) =>
        unchecked((int)(((uint)(epochNanos / NanosPerMilli % 1000) << 22) | (uint)(sequence & SequenceMask)));

    /// <summary>
    /// Gets the price of a row of the table.
    /// </summary>
    /// <param name="row">The row, from 0 to <see cref="TableSize"/> - 1.</param>
    /// <returns>The price.</returns>
    public double PriceAt(int row) =>
        _prices[row];

    /// <summary>
    /// Gets the size of a row of the table.
    /// </summary>
    /// <param name="row">The row, from 0 to <see cref="TableSize"/> - 1.</param>
    /// <returns>The size.</returns>
    public double SizeAt(int row) =>
        _sizes[row];

    /// <summary>
    /// Fills a batch: one draw per event picks the symbol and the row, the event gets the time of the batch, the
    /// next sequence of the instance and the price and size of the row (a Quote its ask from the next row).
    /// </summary>
    /// <param name="batch">The batch to fill, at least <paramref name="count"/> long.</param>
    /// <param name="count">The number of events.</param>
    /// <param name="reuse">
    /// True to stamp the pool event of the symbol in place and publish it: a symbol drawn twice appears twice with
    /// the later stamp. False to publish a new copy of the pool event.
    /// </param>
    /// <param name="epochNanos">The time of the batch in nanoseconds since the epoch.</param>
    public void Fill(IEventType[] batch, int count, bool reuse, long epochNanos)
    {
        if (count > batch.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "The batch is shorter than the count.");
        }

        for (var i = 0; i < count; i++)
        {
            var draw = _random.Next();
            var index = (int)((draw >> 32) % (ulong)_symbols.Count);
            var row = (int)((draw >> 8) % TableSize);
            var sequence = (int)(_sequence++ & SequenceMask);
            IEventType target;
            if (reuse)
            {
                target = _events[index] ??= Create(_symbols[index], true);
            }
            else
            {
                target = Create(_symbols[index], false);
            }

            Stamp(target, epochNanos, sequence, row);
            batch[i] = target;
        }
    }

    private IEventType Create(string symbol, bool pooled)
    {
        if (pooled)
        {
            CreatedEvents++;
        }

        return _kind switch
        {
            NetTestEventKind.Trade => new Trade(symbol),
            NetTestEventKind.TimeAndSale => new TimeAndSale(symbol),
            _ => new Quote(symbol),
        };
    }

    private void Stamp(IEventType target, long epochNanos, int sequence, int row)
    {
        var nanoPart = (int)(epochNanos % NanosPerMilli);
        switch (target)
        {
            case Trade trade:
                trade.TimeSequence = PackTimeSequence(epochNanos, sequence);
                trade.TimeNanoPart = nanoPart;
                trade.Price = _prices[row];
                trade.Size = _sizes[row];
                break;
            case TimeAndSale sale:
                sale.Index = PackTimeSequence(epochNanos, sequence);
                sale.TimeNanoPart = nanoPart;
                sale.Price = _prices[row];
                sale.Size = _sizes[row];
                break;
            case Quote quote:
                var askRow = (row + 1) % TableSize;
                var millis = epochNanos / NanosPerMilli;

                // The sequence goes first: setting a time recomputes the packed field from it.
                quote.Sequence = sequence;
                quote.BidTime = millis;
                quote.AskTime = millis;
                quote.TimeNanoPart = nanoPart;
                quote.BidPrice = _prices[row];
                quote.BidSize = _sizes[row];
                quote.AskPrice = _prices[askRow];
                quote.AskSize = _sizes[askRow];
                break;
        }
    }
}
