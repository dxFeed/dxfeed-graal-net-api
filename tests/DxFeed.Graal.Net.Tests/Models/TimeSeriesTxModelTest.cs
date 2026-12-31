// <copyright file="TimeSeriesTxModelTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Models;
using DxFeed.Graal.Net.Native.Executors;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// The listeners of the time series transaction model through a local hub with published candles.
/// </summary>
[TestFixture]
public class TimeSeriesTxModelTest
{
    private const string Symbol = "TS-TX-TEST{=d}";

    private readonly List<(List<long> Times, bool IsSnapshot)> _calls = new();
    private InPlaceExecutor _executor = null!;
    private DXEndpoint _endpoint = null!;
    private DXPublisher _publisher = null!;

    [SetUp]
    public void SetUp()
    {
        _calls.Clear();
        _executor = InPlaceExecutor.Create();
        _endpoint = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.LocalHub).WithExecutor(_executor).Build();
        _publisher = _endpoint.GetPublisher();
    }

    [TearDown]
    public void TearDown()
    {
        _endpoint.Dispose();
        _executor.Dispose();
    }

    [Test]
    public void ListenerReceivesTheTransactionsWithoutASource()
    {
        using var model = Builder()
            .WithListener((events, isSnapshot) => _calls.Add((Times(events), isSnapshot)))
            .Build();
        _executor.ProcessAllPendingTasks();

        Publish(Candle(2_000), Candle(3_000));
        Assert.That(_calls.SelectMany(call => call.Times), Is.EquivalentTo(new long[] { 2_000, 3_000 }));

        _calls.Clear();
        Publish(Candle(4_000));
        Assert.That(_calls, Is.EqualTo(new[] { (new List<long> { 4_000 }, false) }));
    }

    /// <summary>
    /// A listener with a source is set only by the builder of <see cref="IndexedTxModel{TE}"/>: this builder must not
    /// inherit such a method from the common base either.
    /// </summary>
    [Test]
    public void TheBuilderTakesOnlyAListenerWithoutASource()
    {
        var parameters = typeof(TimeSeriesTxModel<Candle>.Builder).GetMethods()
            .Where(method => method.Name == nameof(TimeSeriesTxModel<Candle>.Builder.WithListener))
            .Select(method => method.GetParameters().Single().ParameterType);

        Assert.That(parameters, Is.EqualTo(new[] { typeof(TimeSeriesTxModelListener<Candle>) }));
    }

    private static Candle Candle(long time) =>
        new(CandleSymbol.ValueOf(Symbol)) { Time = time, Close = time };

    private static List<long> Times(IEnumerable<Candle> events) =>
        events.Select(candle => candle.Time).ToList();

    private TimeSeriesTxModel<Candle>.Builder Builder() =>
        TimeSeriesTxModel<Candle>.NewBuilder()
            .WithFeed(_endpoint.GetFeed())
            .WithSymbol(Symbol)
            .WithFromTime(1_000);

    private void Publish(params Candle[] candles)
    {
        _publisher.PublishEvents(candles);
        _executor.ProcessAllPendingTasks();
    }
}
