// <copyright file="CmdArgsUtilTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Utils;

[TestFixture]
public class CmdArgsUtilTest
{
    [Test]
    public void ParseSymbolsKeepsTheCommasOfTheAttributes() =>
        Assert.That(
            CmdArgsUtil.ParseSymbols("IBM,AAPL{=d,price=bid}"),
            Is.EquivalentTo(new[] { "IBM", "AAPL{=d,price=bid}" }));

    [Test]
    public void ParseTypesIgnoresTheCaseSpacesAndRepeats() =>
        Assert.That(
            CmdArgsUtil.ParseTypes("quote, Trade,,QUOTE"),
            Is.EquivalentTo(new[] { typeof(Quote), typeof(Trade) }));

    [Test]
    public void ParseTypesRejectsAnUnknownType() =>
        Assert.That(() => CmdArgsUtil.ParseTypes("Quote,NoSuchEvent"), Throws.ArgumentException);

    [Test]
    public void ParseFromTimeUsesTheDefaultTimeFormat() =>
        Assert.That(
            CmdArgsUtil.ParseFromTime("20240131-120000Z"),
            Is.EqualTo(new DateTimeOffset(2024, 1, 31, 12, 0, 0, TimeSpan.Zero)));

    [Test]
    public void ParsePropertiesTrimsTheKeysAndValues() =>
        Assert.That(
            CmdArgsUtil.ParseProperties("a=1, b = 2 ,,a=3"),
            Is.EquivalentTo(new Dictionary<string, string> { ["a"] = "3", ["b"] = "2" }));

    [TestCase("a")]
    [TestCase("a=1=2")]
    public void ParsePropertiesRejectsAWrongPair(string properties) =>
        Assert.That(() => CmdArgsUtil.ParseProperties(properties), Throws.ArgumentException);
}
