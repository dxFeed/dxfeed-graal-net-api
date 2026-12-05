// <copyright file="EventToStringCultureTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using System.Reflection;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Events;

[TestFixture]
public class EventToStringCultureTest
{
    private static IEnumerable<Type> EventTypes() =>
        typeof(Profile).Assembly.GetTypes()
            .Where(t => typeof(IEventType).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .Where(t => t.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(t => t.FullName, StringComparer.Ordinal);

    [Test]
    public void EveryEventTypeIsCovered() =>
        Assert.That(EventTypes().Count(), Is.GreaterThanOrEqualTo(17));

    [Test]
    public void TheToStringOfEveryEventDoesNotDependOnTheCulture(
        [ValueSource(nameof(EventTypes))] Type eventType,
        [Values(-1234.5, double.NaN, double.PositiveInfinity)] double value)
    {
        var e = Fill(Activator.CreateInstance(eventType)!, value);
        var expected = Format(e, CultureInfo.InvariantCulture);
        var actual = Format(e, HostileCulture());

        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void TheToStringOfProfilePrintsTheNumbersAsJavaDoes()
    {
        var profile = new Profile("AAPL") { High52WeekPrice = 360.83, HighLimitPrice = double.NaN };

        var text = Format(profile, HostileCulture());

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("high52WeekPrice=360.83"));
            Assert.That(text, Does.Contain("highLimitPrice=NaN"));
        });
    }

    [Test]
    public void TheCandleSymbolAttributesDoNotDependOnTheCulture()
    {
        // A whole value is printed as a long, a fractional one as a double: both must be invariant.
        var wholePriceLevel = CandlePriceLevel.ValueOf(-2);
        var priceLevel = CandlePriceLevel.ValueOf(-0.5);
        var period = CandlePeriod.ValueOf(1.5, CandleType.Minute);

        Assert.Multiple(() =>
        {
            Assert.That(Format(wholePriceLevel, HostileCulture()), Is.EqualTo("-2"));
            Assert.That(Format(priceLevel, HostileCulture()), Is.EqualTo("-0.5"));
            Assert.That(Format(period, HostileCulture()), Is.EqualTo(Format(period, CultureInfo.InvariantCulture)));
            Assert.That(Format(period, HostileCulture()), Does.StartWith("1.5"));
        });
    }

    // A culture that differs from the invariant one in every symbol a number may be printed with.
    private static CultureInfo HostileCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        var format = culture.NumberFormat;
        format.NumberDecimalSeparator = ",";
        format.NumberGroupSeparator = " ";
        format.NegativeSign = "~";
        format.PositiveSign = "#";
        format.NaNSymbol = "nan";
        format.PositiveInfinitySymbol = "inf";
        format.NegativeInfinitySymbol = "~inf";
        return culture;
    }

    private static string Format(object e, CultureInfo culture)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = culture;
        try
        {
            return e.ToString()!;
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    // Sets every writable number of the event; a setter that rejects the value keeps the default.
    private static object Fill(object e, double value)
    {
        foreach (var property in e.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite || property.GetSetMethod() == null || property.Name is "EventFlags" or "Index")
            {
                continue;
            }

            object? number = Type.GetTypeCode(property.PropertyType) switch
            {
                TypeCode.Double => value,
                TypeCode.Single => (float)value,
                TypeCode.Decimal => -1234.5m,
                TypeCode.Int32 => -12,
                TypeCode.Int64 => -12L,
                _ => null,
            };

            if (number == null)
            {
                continue;
            }

            try
            {
                property.SetValue(e, number);
            }
            catch (TargetInvocationException)
            {
                // Out of the range of the property.
            }
        }

        return e;
    }
}
