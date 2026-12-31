// <copyright file="ReflectionUtilTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Utils;

[TestFixture]
public class ReflectionUtilTest
{
    [Test]
    public void TheInheritedTypesAreConcreteClasses()
    {
        var types = ReflectionUtil.GetInheritedTypes(typeof(IEventType)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(types, Does.Contain(typeof(Quote)).And.Contain(typeof(Order)));
            Assert.That(types, Does.Not.Contain(typeof(MarketEvent)).And.Not.Contain(typeof(IEventType)));
            Assert.That(
                ReflectionUtil.GetInheritedTypesDictionary(typeof(IEventType)),
                Is.EquivalentTo(types.ToDictionary(type => type.Name)));
            Assert.That(
                ReflectionUtil.GetInheritedTypesString(typeof(IEventType)),
                Is.EqualTo(string.Join(",", types.Select(type => type.Name))));
        });
    }

    [Test]
    public void TheTypesStringHasTheNamesOrTheKeys()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReflectionUtil.CreateTypesString(new[] { typeof(Quote), typeof(Trade) }), Is.EqualTo("Quote,Trade"));
            Assert.That(
                ReflectionUtil.CreateTypesString(new Dictionary<string, Type> { ["Q"] = typeof(Quote) }),
                Is.EqualTo("Q"));
        });
    }
}
