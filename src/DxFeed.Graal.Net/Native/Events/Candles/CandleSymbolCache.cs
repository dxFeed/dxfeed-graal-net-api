// <copyright file="CandleSymbolCache.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Concurrent;
using System.Threading;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Events.Candles;

/// <summary>
/// The candle symbols of received candles, each parsed once. A subscription receives the same few symbols over and
/// over, and parsing a candle symbol costs several times more than the rest of the event; <see cref="CandleSymbol"/>
/// does not change after it is made, so the events of one symbol share one instance. Safe for concurrent use.
/// </summary>
internal static class CandleSymbolCache
{
    /// <summary>
    /// The most symbols the cache holds: enough for a subscription to the candles of a few thousand symbols. Symbols
    /// beyond it are parsed every time, as without the cache.
    /// </summary>
    internal const int Capacity = 4096;

    /// <summary>
    /// How often, at most, a full cache is emptied, in milliseconds: the symbols of subscriptions that are gone make
    /// room for new ones, and a subscription to more symbols than the cache holds does not refill it with every event.
    /// </summary>
    internal const int EmptyIntervalMillis = 60_000;

    private static readonly ConcurrentDictionary<string, Entry> Entries = new(StringComparer.Ordinal);

    // The number of symbols added since the cache was last emptied; not ConcurrentDictionary.Count, which takes every
    // lock of the dictionary. Approximate when threads empty the cache and add at once, which only lets it hold a few
    // symbols more or less.
    private static int _added;

    // Environment.TickCount when the cache was last emptied.
    private static int _emptiedAt = Environment.TickCount;

    // The symbol of the last candle: candles mostly come in runs of one symbol, and this one is found by comparing
    // the native bytes, without decoding the string.
    private static volatile Entry? _last;

    /// <summary>
    /// Gets the candle symbol of a native event symbol: the same as <see cref="CandleSymbol.ValueOf(string)"/> of the
    /// decoded string.
    /// </summary>
    /// <param name="symbol">The native UTF-8 symbol.</param>
    /// <returns>The candle symbol.</returns>
    public static unsafe CandleSymbol Get(StringNative symbol)
    {
        var bytes = (byte*)symbol.NativeStringPtr;
        if (bytes == null)
        {
            return CandleSymbol.ValueOf(null);
        }

        var last = _last;
        if (last != null && last.Matches(bytes))
        {
            return last.Symbol;
        }

        var text = Utf8StringMarshaler.PtrToStringUTF8(symbol.NativeStringPtr)!;
        if (!Entries.TryGetValue(text, out var entry))
        {
            entry = new Entry(bytes, CandleSymbol.ValueOf(text));
            if (Volatile.Read(ref _added) >= Capacity && !EmptyWhenDue())
            {
                // Full: the symbol stays out of the cache and only the run of candles it starts reuses it.
                _last = entry;
                return entry.Symbol;
            }

            if (Entries.TryAdd(text, entry))
            {
                Interlocked.Increment(ref _added);
            }
        }

        _last = entry;
        return entry.Symbol;
    }

    /// <summary>
    /// Empties the cache; for tests.
    /// </summary>
    internal static void Clear()
    {
        Entries.Clear();
        Interlocked.Exchange(ref _added, 0);
        Volatile.Write(ref _emptiedAt, Environment.TickCount);
        _last = null;
    }

    /// <summary>
    /// Makes the next new symbol that finds the cache full empty it, as if a minute had passed; for tests.
    /// </summary>
    internal static void MakeEmptyingDue() =>
        Volatile.Write(ref _emptiedAt, unchecked(Environment.TickCount - EmptyIntervalMillis));

    // Empties the full cache if it was last emptied at least EmptyIntervalMillis ago; one thread of those that see it
    // due does it. TickCount wraps around every 49.7 days and turns negative after 24.9, so the difference is taken as
    // unsigned: right for up to 49.7 days since the last emptying, and beyond that at most a minute late.
    private static bool EmptyWhenDue()
    {
        var emptiedAt = Volatile.Read(ref _emptiedAt);
        var now = Environment.TickCount;
        if (unchecked((uint)(now - emptiedAt)) < EmptyIntervalMillis ||
            Interlocked.CompareExchange(ref _emptiedAt, now, emptiedAt) != emptiedAt)
        {
            return false;
        }

        Entries.Clear();
        Interlocked.Exchange(ref _added, 0);
        return true;
    }

    private sealed class Entry
    {
        private readonly byte[] _utf8;

        public unsafe Entry(byte* utf8, CandleSymbol symbol)
        {
            var length = 0;
            while (utf8[length] != 0)
            {
                ++length;
            }

            _utf8 = new byte[length];
            for (var i = 0; i < length; ++i)
            {
                _utf8[i] = utf8[i];
            }

            Symbol = symbol;
        }

        public CandleSymbol Symbol { get; }

        // Stops at the first byte that differs, so it never reads past the terminating zero of a shorter string.
        public unsafe bool Matches(byte* utf8)
        {
            for (var i = 0; i < _utf8.Length; ++i)
            {
                if (utf8[i] != _utf8[i])
                {
                    return false;
                }
            }

            return utf8[_utf8.Length] == 0;
        }
    }
}
