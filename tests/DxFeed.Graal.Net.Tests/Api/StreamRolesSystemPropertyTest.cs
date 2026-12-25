// <copyright file="StreamRolesSystemPropertyTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Tape;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// The roles <see cref="Role.StreamFeed"/>, <see cref="Role.StreamPublisher"/> and <see cref="Role.LocalHub"/> take the
/// defaults of their properties from the system properties, and a property of the builder takes precedence. The
/// property is the event time: without it an endpoint drops the event time of the events.
/// </summary>
[TestFixture]
[NonParallelizable] // Changes a system property of the process.
public class StreamRolesSystemPropertyTest
{
    private const string Symbol = "AAPL";
    private const long Time = 1_700_000_000_000;

    private string _file = null!;

    [SetUp]
    public void CreateFileName() =>
        _file = Path.Combine(Path.GetTempPath(), $"dxfeed-graal-net-stream-roles-{Guid.NewGuid():N}.qds");

    // A system property cannot be removed; "false" is the default of the event time.
    [TearDown]
    public void Restore()
    {
        SystemProperty.SetProperty(DXEndpointEventTimeProperty, "false");
        File.Delete(_file);
    }

    [TestCase("false", null, ExpectedResult = 0)]
    [TestCase("true", null, ExpectedResult = Time)]
    [TestCase("true", "false", ExpectedResult = 0)]
    [TestCase("false", "true", ExpectedResult = Time)]
    public long StreamFeedReadsTheSystemProperty(string system, string? builder)
    {
        using (var writer = TapeWriter.Open(_file))
        {
            var quote = TapeRecord.Find("Quote");
            writer.BeginRecord(quote, Symbol, timeMillis: Time);
            writer.SetDouble(writer.FindField(quote, "BidPrice"), 10.5);
            writer.EndRecord();
            writer.EndBatch();
            writer.Close();
        }

        return ReadEventTime(system, builder);
    }

    // Without the event time the publisher writes the current time into the tape.
    [TestCase("false", null, ExpectedResult = false)]
    [TestCase("true", null, ExpectedResult = true)]
    [TestCase("true", "false", ExpectedResult = false)]
    public bool StreamPublisherReadsTheSystemProperty(string system, string? builder)
    {
        using (var endpoint = Build(Role.StreamPublisher, system, builder, wildcard: true))
        {
            endpoint.Connect("tape:" + _file);
            endpoint.GetPublisher().PublishEvents(NewQuote());
            endpoint.AwaitProcessed();
            endpoint.CloseAndAwaitTermination();
        }

        return ReadEventTime("false", "true") == Time;
    }

    [TestCase("false", null, ExpectedResult = 0)]
    [TestCase("true", null, ExpectedResult = Time)]
    [TestCase("true", "false", ExpectedResult = 0)]
    public long LocalHubReadsTheSystemProperty(string system, string? builder)
    {
        using var endpoint = Build(Role.LocalHub, system, builder);
        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        using var events = new BlockingCollection<IEventType>();
        subscription.AddEventListener(list => AddAll(events, list));
        subscription.AddSymbols(Symbol);
        endpoint.GetPublisher().PublishEvents(NewQuote());
        Assert.That(events.TryTake(out var received, TimeSpan.FromSeconds(10)), Is.True, "No event");
        return received!.EventTime;
    }

    private static Quote NewQuote() =>
        new(Symbol) { EventTime = Time, BidPrice = 10.5 };

    private static DXEndpoint Build(Role role, string system, string? builder, bool wildcard = false)
    {
        SystemProperty.SetProperty(DXEndpointEventTimeProperty, system);
        var result = NewBuilder().WithRole(role);
        if (builder != null)
        {
            result.WithProperty(DXEndpointEventTimeProperty, builder);
        }

        if (wildcard)
        {
            result.WithProperty(DXFeedWildcardEnableProperty, "true");
        }

        return result.Build();
    }

    private static void AddAll(BlockingCollection<IEventType> events, IEnumerable<IEventType> list)
    {
        foreach (var e in list)
        {
            events.Add(e);
        }
    }

    private long ReadEventTime(string system, string? builder)
    {
        using var events = new BlockingCollection<IEventType>();
        using (var endpoint = Build(Role.StreamFeed, system, builder))
        {
            using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
            subscription.AddEventListener(list => AddAll(events, list));
            subscription.AddSymbols(Symbol);
            endpoint.Connect("file:" + _file + "[speed=max]");
            endpoint.AwaitNotConnected();
            endpoint.CloseAndAwaitTermination();
        }

        return events.Single().EventTime;
    }
}
