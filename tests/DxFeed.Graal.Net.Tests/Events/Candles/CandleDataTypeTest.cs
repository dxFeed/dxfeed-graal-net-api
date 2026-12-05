// <copyright file="CandleDataTypeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Candles;

[TestFixture]
public class CandleDataTypeTest
{
    private static readonly CandleDataType[] DataTypes =
    {
        CandleDataType.Undefined,
        CandleDataType.Source,
        CandleDataType.All,
        CandleDataType.Rth,
        CandleDataType.Eth,
        CandleDataType.Tho,
    };

    [Test]
    public void TheConstantsHaveTheValuesOfJava()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleDataType.AttributeKey, Is.EqualTo("dt"));
            Assert.That(CandleDataType.Source.Value, Is.EqualTo("source"));
            Assert.That(CandleDataType.Tho.Value, Is.EqualTo("tho"));
            Assert.That(CandleDataType.All.Value, Is.EqualTo("all"));
            Assert.That(CandleDataType.Rth.Value, Is.EqualTo("rth"));
            Assert.That(CandleDataType.Eth.Value, Is.EqualTo("eth"));
            Assert.That(CandleDataType.Undefined.Value, Is.Empty);
            Assert.That(CandleDataType.Default, Is.SameAs(CandleDataType.Undefined));
            Assert.That(CandleDataType.Tho.ToFullString(), Is.EqualTo("dt=tho"));
        });
    }

    [Test]
    public void ParseRecognizesThePredefinedDataTypesInLowerCaseOnly()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleDataType.Parse("source"), Is.SameAs(CandleDataType.Source));
            Assert.That(CandleDataType.Parse("SOURCE"), Is.Not.EqualTo(CandleDataType.Source));
            Assert.That(CandleDataType.Parse("tho"), Is.SameAs(CandleDataType.Tho));
            Assert.That(CandleDataType.Parse("THO"), Is.Not.EqualTo(CandleDataType.Tho));
            Assert.That(CandleDataType.Parse("all"), Is.SameAs(CandleDataType.All));
            Assert.That(CandleDataType.Parse("ALL"), Is.Not.EqualTo(CandleDataType.All));
            Assert.That(CandleDataType.Parse("rth"), Is.SameAs(CandleDataType.Rth));
            Assert.That(CandleDataType.Parse("RTH"), Is.Not.EqualTo(CandleDataType.Rth));
            Assert.That(CandleDataType.Parse("eth"), Is.SameAs(CandleDataType.Eth));
            Assert.That(CandleDataType.Parse("ETH"), Is.Not.EqualTo(CandleDataType.Eth));
            Assert.That(CandleDataType.Parse(string.Empty), Is.SameAs(CandleDataType.Default));
            Assert.That(CandleDataType.Parse(null), Is.SameAs(CandleDataType.Default));
            Assert.That(CandleDataType.Parse(" "), Is.Not.EqualTo(CandleDataType.Default));

            foreach (var type in DataTypes)
            {
                Assert.That(type.ToString(), Is.EqualTo(type.Value));
                Assert.That(CandleDataType.Parse(type.ToString()), Is.SameAs(type));
            }
        });
    }

    [Test]
    public void AnOtherValueIsKeptAsADataTypeOfItsOwn()
    {
        var custom = CandleDataType.Parse("custom");
        Assert.Multiple(() =>
        {
            Assert.That(custom.Value, Is.EqualTo("custom"));
            Assert.That(custom, Is.EqualTo(CandleDataType.Parse("custom")));
            Assert.That(custom.GetHashCode(), Is.EqualTo(CandleDataType.Parse("custom").GetHashCode()));
            Assert.That(custom, Is.Not.EqualTo(CandleDataType.Parse("Custom")));
            Assert.That(CandleDataType.Parse("THO").Value, Is.EqualTo("THO"));
        });
    }

    [Test]
    public void GetAttributeForSymbolReadsTheDtAttribute()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleDataType.GetAttributeForSymbol(null), Is.SameAs(CandleDataType.Default));
            Assert.That(CandleDataType.GetAttributeForSymbol("AAPL"), Is.SameAs(CandleDataType.Default));
            Assert.That(CandleDataType.GetAttributeForSymbol("AAPL{=d}"), Is.SameAs(CandleDataType.Default));
            Assert.That(CandleDataType.GetAttributeForSymbol("AAPL{dt=}"), Is.SameAs(CandleDataType.Default));
            Assert.That(CandleDataType.GetAttributeForSymbol("AAPL{=d,dt=tho}"), Is.SameAs(CandleDataType.Tho));
            Assert.That(CandleDataType.GetAttributeForSymbol("AAPL{dt=xyz}").Value, Is.EqualTo("xyz"));
        });
    }

    [Test]
    public void NormalizeAttributeForSymbolRemovesOnlyTheDefaultDataType()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleDataType.NormalizeAttributeForSymbol(null), Is.Null);
            Assert.That(CandleDataType.NormalizeAttributeForSymbol("AAPL"), Is.EqualTo("AAPL"));
            Assert.That(CandleDataType.NormalizeAttributeForSymbol("AAPL{dt=}"), Is.EqualTo("AAPL"));
            Assert.That(
                CandleDataType.NormalizeAttributeForSymbol("AAPL{=d,dt=,price=bid}"),
                Is.EqualTo("AAPL{=d,price=bid}"));
            Assert.That(CandleDataType.NormalizeAttributeForSymbol("AAPL{=d,dt=tho}"), Is.EqualTo("AAPL{=d,dt=tho}"));
            Assert.That(CandleDataType.NormalizeAttributeForSymbol("AAPL{dt=THO}"), Is.EqualTo("AAPL{dt=THO}"));
        });
    }

    [Test]
    public void ChangeAttributeForSymbolSetsOrRemovesTheAttribute()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleDataType.All.ChangeAttributeForSymbol("AAPL"), Is.EqualTo("AAPL{dt=all}"));
            Assert.That(CandleDataType.All.ChangeAttributeForSymbol("AAPL{dt=tho}"), Is.EqualTo("AAPL{dt=all}"));
            Assert.That(CandleDataType.Default.ChangeAttributeForSymbol("AAPL{=d,dt=tho}"), Is.EqualTo("AAPL{=d}"));
            Assert.That(CandleDataType.Parse("x").ChangeAttributeForSymbol("AAPL&Q"), Is.EqualTo("AAPL&Q{dt=x}"));
        });
    }

    [Test]
    public void TheCandleSymbolNormalizesTheDataTypeAsInJava()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CandleSymbol.ValueOf("IBM", CandleDataType.Source).ToString(), Is.EqualTo("IBM{dt=source}"));
            Assert.That(CandleSymbol.ValueOf("IBM", CandleDataType.Tho).ToString(), Is.EqualTo("IBM{dt=tho}"));
            Assert.That(CandleSymbol.ValueOf("IBM", CandleDataType.All).ToString(), Is.EqualTo("IBM{dt=all}"));
            Assert.That(CandleSymbol.ValueOf("IBM", CandleDataType.Rth).ToString(), Is.EqualTo("IBM{dt=rth}"));
            Assert.That(CandleSymbol.ValueOf("IBM", CandleDataType.Eth).ToString(), Is.EqualTo("IBM{dt=eth}"));
            Assert.That(CandleSymbol.ValueOf("IBM", CandleDataType.Undefined).ToString(), Is.EqualTo("IBM"));

            Assert.That(CandleSymbol.ValueOf("IBM{=15m,dt=,price=bid}").ToString(), Is.EqualTo("IBM{=15m,price=bid}"));
            Assert.That(
                CandleSymbol.ValueOf("IBM{=15m,dt=all,price=bid}", CandleDataType.Undefined).ToString(),
                Is.EqualTo("IBM{=15m,price=bid}"));
            Assert.That(
                CandleSymbol.ValueOf("IBM{=15m,dt=all,price=bid}", CandleDataType.Source).ToString(),
                Is.EqualTo("IBM{=15m,dt=source,price=bid}"));
        });
    }

    [Test]
    public void TheCandleSymbolParsesTheDataType()
    {
        var symbol = CandleSymbol.ValueOf("AAPL{=d,dt=all}");
        Assert.Multiple(() =>
        {
            Assert.That(symbol.DataType, Is.SameAs(CandleDataType.All));
            Assert.That(symbol.BaseSymbol, Is.EqualTo("AAPL"));
            Assert.That(symbol.Period, Is.EqualTo(CandlePeriod.Day));
            Assert.That(symbol.ToString(), Is.EqualTo("AAPL{=d,dt=all}"));
            Assert.That(CandleSymbol.ValueOf("AAPL").DataType, Is.SameAs(CandleDataType.Default));
            Assert.That(CandleSymbol.ValueOf("AAPL", CandleDataType.Eth).DataType, Is.SameAs(CandleDataType.Eth));
            Assert.That(CandleSymbol.ValueOf("IBM{dt=}").DataType, Is.SameAs(CandleDataType.Default));
            Assert.That(
                () => CandleSymbol.ValueOf("AAPL", CandleDataType.All, CandleDataType.Eth),
                Throws.InvalidOperationException);
        });
    }

    [TestCase("AAPL{=d,dt=tho}")]
    [TestCase("AAPL{=d,dt=all}")]
    [TestCase("AAPL{=d,dt=source}")]
    [TestCase("AAPL&Q{=5m,dt=rth,price=bid,tho=true}")]
    [TestCase("AAPL{=h,a=s,dt=eth,pl=0.5}")]
    [TestCase("AAPL{dt=custom}")]
    public void TheCandleSymbolRoundTrips(string s)
    {
        var symbol = CandleSymbol.ValueOf(s);
        var again = CandleSymbol.ValueOf(symbol.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(symbol.ToString(), Is.EqualTo(s));
            Assert.That(again, Is.EqualTo(symbol));
            Assert.That(again.DataType, Is.EqualTo(symbol.DataType));
            Assert.That(again.DataType, Is.EqualTo(CandleDataType.GetAttributeForSymbol(s)));
        });
    }

    [Test]
    public void TheCandleSymbolRoundTripsRandomAttributes()
    {
        var rnd = new Random(20131202);
        for (var i = 0; i < 1000; i++)
        {
            var baseSymbol = RandomSymbol(rnd);
            var exchange = rnd.Next(2) == 0
                ? CandleExchange.Composite
                : CandleExchange.ValueOf(
                    MarketEventSymbols.SupportedExchanges[rnd.Next(MarketEventSymbols.SupportedExchanges.Length)]);
            var period = CandlePeriod.ValueOf(rnd.Next(1, 11), CandleType.Minute);
            var session = rnd.Next(2) == 0 ? CandleSession.Any : CandleSession.Regular;
            var priceLevel = CandlePriceLevel.ValueOf(rnd.Next(21) / 10.0);
            var j = rnd.Next(DataTypes.Length + 1);
            var dataType = CandleDataType.Parse(j == DataTypes.Length ? RandomSymbol(rnd) : DataTypes[j].ToString());

            var symbol0 = CandleSymbol.ValueOf(baseSymbol, exchange, period, session, priceLevel, dataType);
            var symbol1 = CandleSymbol.ValueOf(symbol0.ToString());
            Assert.Multiple(() =>
            {
                Assert.That(symbol1.BaseSymbol, Is.EqualTo(baseSymbol));
                Assert.That(symbol1.Exchange, Is.EqualTo(exchange));
                Assert.That(symbol1.Period, Is.EqualTo(period));
                Assert.That(symbol1.Session, Is.SameAs(session));
                Assert.That(symbol1.PriceLevel, Is.EqualTo(priceLevel));
                Assert.That(symbol1.DataType, Is.EqualTo(dataType));
                Assert.That(symbol1, Is.EqualTo(symbol0));
            });
        }
    }

    private static string RandomSymbol(Random rnd)
    {
        var chars = new char[rnd.Next(5) + 1];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = (char)('A' + rnd.Next('Z' - 'A' + 1));
        }

        return new string(chars);
    }
}
