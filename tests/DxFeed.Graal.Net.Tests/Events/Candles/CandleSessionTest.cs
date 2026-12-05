// <copyright file="CandleSessionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Candles;

namespace DxFeed.Graal.Net.Tests.Events.Candles;

[TestFixture]
public class CandleSessionTest
{
    // As Java Boolean.parseBoolean: only "true" in any case is the regular session.
    [TestCase("IBM", "Any")]
    [TestCase("IBM{tho=true}", "Regular")]
    [TestCase("IBM{tho=TRUE}", "Regular")]
    [TestCase("IBM{tho=True}", "Regular")]
    [TestCase("IBM{tho=false}", "Any")]
    [TestCase("IBM{tho=foo}", "Any")]
    [TestCase("IBM{tho=}", "Any")]
    [TestCase("IBM{tho=1}", "Any")]
    [TestCase("IBM{tho=t}", "Any")]
    public void GetAttributeForSymbolIsAsInJava(string symbol, string session) =>
        Assert.That(CandleSession.GetAttributeForSymbol(symbol).Name, Is.EqualTo(session));

    [TestCase(null, null)]
    [TestCase("IBM", "IBM")]
    [TestCase("IBM{tho=true}", "IBM{tho=true}")]
    [TestCase("IBM{tho=TRUE}", "IBM{tho=true}")]
    [TestCase("IBM{tho=false}", "IBM")]
    [TestCase("IBM{tho=FALSE}", "IBM")]
    [TestCase("IBM{tho=foo}", "IBM")]
    [TestCase("IBM{tho=}", "IBM")]
    [TestCase("IBM{=d,tho=false}", "IBM{=d}")]
    [TestCase("IBM{=d,price=bid,tho=false}", "IBM{=d,price=bid}")]
    [TestCase("IBM&Q{tho=false}", "IBM&Q")]
    [TestCase("IBM{=d,tho=True}", "IBM{=d,tho=true}")]
    public void NormalizeAttributeForSymbolRemovesTheDefaultSession(string? symbol, string? expected)
    {
        var normalized = CandleSession.NormalizeAttributeForSymbol(symbol);
        Assert.Multiple(() =>
        {
            Assert.That(normalized, Is.EqualTo(expected));
            Assert.That(CandleSession.NormalizeAttributeForSymbol(normalized), Is.EqualTo(normalized));
        });
    }

    [TestCase("IBM{tho=false}")]
    [TestCase("IBM{tho=foo}")]
    [TestCase("IBM{tho=}")]
    public void CandleSymbolWithTheDefaultSessionEqualsTheSymbolWithoutIt(string symbol)
    {
        var candleSymbol = CandleSymbol.ValueOf(symbol);
        Assert.Multiple(() =>
        {
            Assert.That(candleSymbol, Is.EqualTo(CandleSymbol.ValueOf("IBM")));
            Assert.That(candleSymbol.ToString(), Is.EqualTo("IBM"));
            Assert.That(candleSymbol.Session, Is.SameAs(CandleSession.Default));
        });
    }

    [Test]
    public void CandleSymbolWritesTheRegularSessionAsTrue()
    {
        var candleSymbol = CandleSymbol.ValueOf("IBM{=d,tho=TRUE}");
        Assert.Multiple(() =>
        {
            Assert.That(candleSymbol.ToString(), Is.EqualTo("IBM{=d,tho=true}"));
            Assert.That(candleSymbol.Session, Is.SameAs(CandleSession.Regular));
            Assert.That(CandleSymbol.ValueOf(candleSymbol.ToString()), Is.EqualTo(candleSymbol));
        });
    }

    [Test]
    public void ChangeAttributeForSymbolRoundTrips()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleSession.Regular.ChangeAttributeForSymbol("IBM{=d}"), Is.EqualTo("IBM{=d,tho=true}"));
            Assert.That(CandleSession.Default.ChangeAttributeForSymbol("IBM{=d,tho=true}"), Is.EqualTo("IBM{=d}"));
            Assert.That(
                CandleSymbol.ValueOf("IBM", CandleSession.Regular).ToString(),
                Is.EqualTo("IBM{tho=true}"));
            Assert.That(CandleSymbol.ValueOf("IBM", CandleSession.Default).ToString(), Is.EqualTo("IBM"));
        });
    }
}
