// <copyright file="CandleSymbolTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using DxFeed.Graal.Net.Events.Candles;

namespace DxFeed.Graal.Net.Tests.Events.Candles;

[TestFixture]
public class CandleSymbolTest
{
    [Test]
    public void CandleSymbolsOfNullAreEqual()
    {
        var symbol = CandleSymbol.ValueOf(null);
        var other = CandleSymbol.ValueOf(null);
        Assert.Multiple(() =>
        {
            Assert.That(symbol.Symbol, Is.Null);
            Assert.That(symbol, Is.EqualTo(other));
            Assert.That(symbol.GetHashCode(), Is.EqualTo(other.GetHashCode()));
        });
    }

    [Test]
    public void CandleSymbolOfNullIsNotEqualToAnotherSymbol()
    {
        var symbol = CandleSymbol.ValueOf(null);
        var other = CandleSymbol.ValueOf("AAPL{=5m}");
        Assert.Multiple(() =>
        {
            Assert.That(symbol, Is.Not.EqualTo(other));
            Assert.That(other, Is.Not.EqualTo(symbol));
        });
    }

    [Test]
    public void CandleSymbolOfNullIsASetElement()
    {
        var symbols = new HashSet<CandleSymbol> { CandleSymbol.ValueOf(null), CandleSymbol.ValueOf("AAPL") };
        Assert.Multiple(() =>
        {
            Assert.That(symbols.Add(CandleSymbol.ValueOf(null)), Is.False);
            Assert.That(symbols, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void SymbolsEqualByTheNormalizedString()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleSymbol.ValueOf("AAPL{=5m,price=last}"), Is.EqualTo(CandleSymbol.ValueOf("AAPL{=5m}")));
            Assert.That(
                CandleSymbol.ValueOf("AAPL{=5m,price=last}").GetHashCode(),
                Is.EqualTo(CandleSymbol.ValueOf("AAPL{=5m}").GetHashCode()));
            Assert.That(CandleSymbol.ValueOf("AAPL{=5m}"), Is.Not.EqualTo(CandleSymbol.ValueOf("AAPL{=1m}")));
        });
    }

    // As for the other events, not the string "null" that ToString gives; the Java API keeps null too.
    [Test]
    public void CandleOfNullSymbolHasNoEventSymbol()
    {
        var candle = new Candle { EventSymbol = null };
        Assert.Multiple(() =>
        {
            Assert.That(candle.CandleSymbol, Is.EqualTo(CandleSymbol.ValueOf(null)));
            Assert.That(candle.EventSymbol, Is.Null);
            Assert.That(candle.CandleSymbol!.ToString(), Is.EqualTo("null"));
            Assert.That(new Candle(CandleSymbol.ValueOf("AAPL{=5m}")).EventSymbol, Is.EqualTo("AAPL{=5m}"));
        });
    }
}
