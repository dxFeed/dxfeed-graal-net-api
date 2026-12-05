// <copyright file="MarketEventSymbolsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using System.Text.RegularExpressions;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events.Market;

[TestFixture]
public class MarketEventSymbolsTest
{
    // The cases of the Java MarketEventSymbolsTest.testSpreadSymbol.
    [TestCase("", "")]
    [TestCase("A:0", "")]
    [TestCase("A:1", "A")]
    [TestCase("A:-1", "=-A")]
    [TestCase("A:2", "=2*A")]
    [TestCase("A:-2", "=-2*A")]
    [TestCase("A:0.5", "=0.5*A")]
    [TestCase("A:-0.5", "=-0.5*A")]
    [TestCase("A:1,B:1", "=A+B")]
    [TestCase("A:1,B:-1", "=A-B")]
    [TestCase("A:-1,B:1", "=B-A")]
    [TestCase("A:-1,B:-1", "=-B-A")]
    [TestCase("A:2,B:1", "=2*A+B")]
    [TestCase("A:1,B:2", "=2*B+A")]
    [TestCase("A:1,B:-2,C:0", "=A-2*B")]
    [TestCase(
        "A:1,B:2,C:3,D:4,E:1,F:2,G:3,H:4,I:-1.5,J:-1.5,K:-0.5,L:-0.5,M:0,N:0,P:0.5,Q:0.5,MarketEventSymbolsTest:1",
        "=4*D+4*H+3*C+3*G+2*B+2*F+A+E+MarketEventSymbolsTest+0.5*P+0.5*Q-0.5*L-0.5*K-1.5*J-1.5*I")]

    // The cases of the C++ API: the formatting of Java Double.toString and of the (int) cast.
    [TestCase("MSFT:1,AAPL:1,IBM:-1,GOOG:-1", "=AAPL+MSFT-IBM-GOOG")]
    [TestCase("A:0.5,B:-2.5,C:0", "=0.5*A-2.5*B")]
    [TestCase("A:1e-5,B:3e9,C:1e7", "=3.0E9*B+10000000*C+1.0E-5*A")]
    [TestCase("A:2147483647,B:2147483648", "=2.147483648E9*B+2147483647*A")]
    [TestCase("A:0,B:-0", "")]
    [TestCase("A:0.001,B:0.0001,C:1.5e10,D:12345.678", "=1.5E10*C+12345.678*D+0.001*A+1.0E-4*B")]
    [TestCase("A:123456789.5,B:1e21,C:1.25e-10", "=1.0E21*B+1.234567895E8*A+1.25E-10*C")]
    [TestCase("A:0.1,B:9999999.5", "=9999999.5*B+0.1*A")]

    // The shortest digits that round-trip: 16 for 2^-54, 17 for 0.1 + 0.2.
    [TestCase("A:5.551115123125783E-17", "=5.551115123125783E-17*A")]
    [TestCase("A:0.30000000000000004", "=0.30000000000000004*A")]
    public void BuildSpreadSymbolAsInJava(string spread, string expected) =>
        Assert.That(MarketEventSymbols.BuildSpreadSymbol(Spread(spread)), Is.EqualTo(expected));

    [Test]
    public void BuildSpreadSymbolPrintsInfinityAndPutsNaNLast()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                MarketEventSymbols.BuildSpreadSymbol(new Dictionary<string, double>
                {
                    ["A"] = double.PositiveInfinity, ["B"] = double.NegativeInfinity,
                }),
                Is.EqualTo("=Infinity*A-Infinity*B"));
            Assert.That(
                MarketEventSymbols.BuildSpreadSymbol(new Dictionary<string, double>
                {
                    ["B"] = double.NaN, ["A"] = double.NaN, ["C"] = -1,
                }),
                Is.EqualTo("=-C+NaN*A+NaN*B"));
            Assert.Throws<ArgumentNullException>(() => MarketEventSymbols.BuildSpreadSymbol(null!));
        });
    }

    [Test]
    public void BuildSpreadSymbolDoesNotDependOnTheCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            Assert.That(MarketEventSymbols.BuildSpreadSymbol(Spread("A:0.5,B:-1e-5")), Is.EqualTo("=0.5*A-1.0E-5*B"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Test]
    public void TheExchangeConstantsHaveTheValuesOfJava()
    {
        var all = Enumerable.Range(0, 128).Select(c => ((char)c).ToString()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(MarketEventSymbols.ExchangesPattern, Is.EqualTo("[0-9A-Za-z]"));
            Assert.That(
                string.Concat(all.Where(s => Regex.IsMatch(s, @"\A[0-9A-Za-z]\z"))),
                Is.EqualTo(MarketEventSymbols.SupportedExchanges));
            Assert.That(
                string.Concat(Enumerable.Range('A', 26).Select(c => (char)c)),
                Is.EqualTo(MarketEventSymbols.DefaultExchanges));
        });
    }

    [Test]
    public void GetExchangesByPatternAsInJava()
    {
        Assert.Multiple(() =>
        {
            Assert.That(MarketEventSymbols.GetExchangesByPattern(string.Empty), Is.Empty);
            Assert.That(MarketEventSymbols.GetExchangesByPattern("A-C"), Is.EqualTo("ABC"));
            Assert.That(MarketEventSymbols.GetExchangesByPattern("[0-9]"), Is.EqualTo("0123456789"));
            Assert.That(MarketEventSymbols.GetExchangesByPattern(@"\d"), Is.EqualTo("0123456789"));
            Assert.That(MarketEventSymbols.GetExchangesByPattern("XYZ"), Is.EqualTo("XYZ"));
            Assert.That(MarketEventSymbols.GetExchangesByPattern("ZYX"), Is.EqualTo("XYZ"));
            Assert.That(
                MarketEventSymbols.GetExchangesByPattern("A-Za-z0-9"),
                Is.EqualTo(MarketEventSymbols.SupportedExchanges));
            Assert.That(
                MarketEventSymbols.GetExchangesByPattern(MarketEventSymbols.ExchangesPattern),
                Is.EqualTo(MarketEventSymbols.SupportedExchanges));
            Assert.That(
                MarketEventSymbols.GetExchangesByPattern("A-Z"),
                Is.EqualTo(MarketEventSymbols.DefaultExchanges));
        });
    }

    [Test]
    public void GetExchangesByPatternRejectsUnsupportedCodesAndInvalidPatterns()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                () => MarketEventSymbols.GetExchangesByPattern("[!-#]"),
                Throws.ArgumentException.With.Message.StartsWith("Unsupported exchange codes: !, \", #"));

            // A dash at the end is not a range.
            Assert.That(
                () => MarketEventSymbols.GetExchangesByPattern("[a-]"),
                Throws.ArgumentException.With.Message.StartsWith("Unsupported exchange codes: -"));
            Assert.That(
                () => MarketEventSymbols.GetExchangesByPattern(@"\w"),
                Throws.ArgumentException.With.Message.StartsWith("Unsupported exchange codes: _"));

            // A reversed range is rejected, as in Java.
            Assert.That(
                () => MarketEventSymbols.GetExchangesByPattern("[z-a]"),
                Throws.ArgumentException.With.Message.StartsWith("Invalid character class: [z-a]"));
            Assert.That(() => MarketEventSymbols.GetExchangesByPattern("z-a"), Throws.ArgumentException);
            Assert.That(() => MarketEventSymbols.GetExchangesByPattern("[^9-0]"), Throws.ArgumentException);
            Assert.That(() => MarketEventSymbols.GetExchangesByPattern("[A-C"), Throws.ArgumentException);
            Assert.That(() => MarketEventSymbols.GetExchangesByPattern(null!), Throws.ArgumentNullException);
        });
    }

    private static Dictionary<string, double> Spread(string s) =>
        s.Length == 0
            ? new Dictionary<string, double>()
            : s.Split(',').Select(leg => leg.Split(':')).ToDictionary(
                leg => leg[0],
                leg => double.Parse(leg[1], CultureInfo.InvariantCulture));
}
