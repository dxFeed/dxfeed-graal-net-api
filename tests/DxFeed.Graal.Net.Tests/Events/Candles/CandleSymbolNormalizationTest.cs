// <copyright file="CandleSymbolNormalizationTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Candles;

namespace DxFeed.Graal.Net.Tests.Events.Candles;

[TestFixture]
public class CandleSymbolNormalizationTest
{
    // The default value of every attribute is removed from the normalized symbol, as in the C++ API.
    [TestCase("IBM{=t}", "IBM")]
    [TestCase("IBM{=T}", "IBM")]
    [TestCase("IBM{=1t}", "IBM")]
    [TestCase("IBM{a=m}", "IBM")]
    [TestCase("IBM{a=M}", "IBM")]
    [TestCase("IBM{price=last}", "IBM")]
    [TestCase("IBM{price=LAST}", "IBM")]
    [TestCase("IBM{price=l}", "IBM")]
    [TestCase("IBM{pl=NaN}", "IBM")]
    [TestCase("IBM{tho=false}", "IBM")]
    [TestCase("IBM{dt=}", "IBM")]
    [TestCase("IBM{=d,a=m,price=last,pl=NaN,tho=false,dt=}", "IBM{=d}")]
    [TestCase("IBM&Q{=t,a=m}", "IBM&Q")]
    public void DefaultAttributesAreRemoved(string symbol, string expected)
    {
        var candleSymbol = CandleSymbol.ValueOf(symbol);
        var bare = CandleSymbol.ValueOf(expected);
        Assert.Multiple(() =>
        {
            Assert.That(candleSymbol.ToString(), Is.EqualTo(expected));
            Assert.That(candleSymbol, Is.EqualTo(bare));
            Assert.That(candleSymbol.GetHashCode(), Is.EqualTo(bare.GetHashCode()));
            Assert.That(candleSymbol.Period, Is.EqualTo(bare.Period));
            Assert.That(candleSymbol.Alignment, Is.SameAs(bare.Alignment));
            Assert.That(candleSymbol.Price, Is.SameAs(bare.Price));
            Assert.That(candleSymbol.PriceLevel, Is.EqualTo(bare.PriceLevel));
            Assert.That(candleSymbol.Session, Is.SameAs(bare.Session));
        });
    }

    // A value other than the default keeps its canonical spelling.
    [TestCase("IBM{=1D}", "IBM{=d}")]
    [TestCase("IBM{a=S}", "IBM{a=s}")]
    [TestCase("IBM{price=BID}", "IBM{price=bid}")]
    [TestCase("IBM{pl=0.50}", "IBM{pl=0.5}")]
    [TestCase("IBM{=5m,a=s,price=mark,pl=0.1,tho=true,dt=tho}", "IBM{=5m,a=s,price=mark,pl=0.1,tho=true,dt=tho}")]
    public void OtherValuesAreKeptInTheCanonicalForm(string symbol, string expected)
    {
        var normalized = CandleSymbol.ValueOf(symbol).ToString();
        Assert.Multiple(() =>
        {
            Assert.That(normalized, Is.EqualTo(expected));
            Assert.That(CandleSymbol.ValueOf(normalized).ToString(), Is.EqualTo(normalized));
        });
    }

    [Test]
    public void TheNormalizersReturnTheSymbolWithoutTheDefaultValue()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandlePeriod.NormalizeAttributeForSymbol("IBM{=t,a=s}"), Is.EqualTo("IBM{a=s}"));
            Assert.That(CandleAlignment.NormalizeAttributeForSymbol("IBM{=d,a=m}"), Is.EqualTo("IBM{=d}"));
            Assert.That(CandlePrice.NormalizeAttributeForSymbol("IBM{=d,price=last}"), Is.EqualTo("IBM{=d}"));
            Assert.That(CandlePriceLevel.NormalizeAttributeForSymbol("IBM{=d,pl=NaN}"), Is.EqualTo("IBM{=d}"));
        });
    }
}
