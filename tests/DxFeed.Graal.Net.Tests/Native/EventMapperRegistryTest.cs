// <copyright file="EventMapperRegistryTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Reflection;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.Events;

namespace DxFeed.Graal.Net.Tests.Native;

/// <summary>
/// Every event code has a mapper in <see cref="EventMapper"/> and a public event class with its
/// <see cref="EventCodeAttribute"/>, and the mapper is the one of that class.
/// </summary>
[TestFixture]
internal sealed class EventMapperRegistryTest
{
    private static IEnumerable<EventCodeNative> MappedCodes =>
#if NET5_0_OR_GREATER
        Enum.GetValues<EventCodeNative>()
#else
        ((EventCodeNative[])Enum.GetValues(typeof(EventCodeNative)))
#endif
            .Where(code => code != EventCodeNative.OrderBase);

    [TestCaseSource(nameof(MappedCodes))]
    public void TheMapperIsTheOneOfTheEventClass(EventCodeNative code)
    {
        var classes = EventClasses().Where(type => EventCodeAttribute.GetEventCode(type) == code).ToList();
        var mapper = EventMapper.GetEventMapperByEventCode(code);

        Assert.Multiple(() =>
        {
            Assert.That(classes, Has.Count.EqualTo(1), $"The public event classes of {code}");
            Assert.That(MappedEventType(mapper.GetType()), Is.EqualTo(classes.FirstOrDefault()));
        });
    }

    [Test]
    public void OrderBaseHasNoMapper() =>
        Assert.Throws<NotImplementedException>(() => EventMapper.GetEventMapperByEventCode(EventCodeNative.OrderBase));

    [Test]
    public void ATypeWithoutAnEventCodeIsRejectedWithoutInternalNames()
    {
        var exception = Assert.Throws<ArgumentException>(() => EventCodeAttribute.GetEventCode(typeof(string)))!;

        Assert.Multiple(() =>
        {
            Assert.That(exception.ParamName, Is.EqualTo("type"));
            Assert.That(exception.Message, Does.StartWith("String is not an event type of this library"));
            Assert.That(exception.Message, Does.Not.Contain(nameof(EventCodeAttribute)));
        });
    }

    [Test]
    public void EveryEventClassHasAnEventCodeOfItsOwn()
    {
        var withoutCode = typeof(IEventType).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsPublic: true }
                           && typeof(IEventType).IsAssignableFrom(type)
                           && type.GetCustomAttribute<EventCodeAttribute>(false) == null)
            .Select(type => type.FullName);

        Assert.That(withoutCode, Is.Empty);
    }

    private static IEnumerable<Type> EventClasses() =>
        typeof(IEventType).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsPublic: true }
                           && typeof(IEventType).IsAssignableFrom(type)
                           && type.GetCustomAttribute<EventCodeAttribute>(false) != null);

    /// <summary>
    /// Gets the event type of a mapper: the first type argument of its <c>EventTypeMapper</c> base.
    /// </summary>
    private static Type? MappedEventType(Type mapperType)
    {
        for (var type = mapperType; type != null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventTypeMapper<,>))
            {
                return type.GetGenericArguments()[0];
            }
        }

        return null;
    }
}
