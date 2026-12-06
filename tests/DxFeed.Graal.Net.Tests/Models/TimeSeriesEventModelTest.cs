// <copyright file="TimeSeriesEventModelTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Models;
using DxFeed.Graal.Net.Native.Executors;
using static DxFeed.Graal.Net.Events.EventFlags;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// The time series model through a local hub with published candles.
/// </summary>
[TestFixture]
public class TimeSeriesEventModelTest
{
    private const string Symbol = "TS-TEST{=d}";

    private InPlaceExecutor _executor = null!;
    private DXEndpoint _endpoint = null!;
    private DXPublisher _publisher = null!;
    private TimeSeriesEventModel<Candle> _model = null!;
    private int _changes;

    [SetUp]
    public void SetUp()
    {
        _executor = InPlaceExecutor.Create();
        _endpoint = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.LocalHub).WithExecutor(_executor).Build();
        _publisher = _endpoint.GetPublisher();
        _model = new TimeSeriesEventModel<Candle>(_endpoint.GetFeed());
        _model.EventsChanged += (_, _) => _changes++;
        _changes = 0;
    }

    [TearDown]
    public void TearDown()
    {
        _model.Dispose();
        _endpoint.Dispose();
        _executor.Dispose();
    }

    [Test]
    public void TestInitialState()
    {
        using var model = new TimeSeriesEventModel<Candle>();
        Assert.Multiple(() =>
        {
            Assert.That(model.Symbol, Is.Null);
            Assert.That(model.FromTime, Is.EqualTo(long.MaxValue));
            Assert.That(model.SizeLimit, Is.EqualTo(int.MaxValue));
            Assert.That(model.GetEvents(), Is.Empty);
            Assert.Throws<ArgumentNullException>(() => _ = new TimeSeriesEventModel<Candle>(null!));
        });
    }

    [Test]
    public void TestCandlesAreOrderedByTime()
    {
        Subscribe(1_000);
        Publish(Candle(2_000, 2), Candle(4_000, 4), Candle(3_000, 3));
        CheckChanged(true);
        Assert.Multiple(() =>
        {
            Assert.That(Times(), Is.EqualTo(new long[] { 2_000, 3_000, 4_000 }));
            Assert.That(_model.GetEvents().Select(candle => candle.Close), Is.EqualTo(new double[] { 2, 3, 4 }));
        });

        Publish(Candle(3_000, 33)); // an update of the candle with the same time
        CheckChanged(true);
        Assert.That(_model.GetEvents()[1].Close, Is.EqualTo(33));

        Publish(Candle(3_000, double.NaN, RemoveEvent));
        CheckChanged(true);
        Assert.That(Times(), Is.EqualTo(new long[] { 2_000, 4_000 }));
    }

    [Test]
    public void TestSnapshotOfANewSubscription()
    {
        Subscribe(1_000);
        Publish(Candle(2_000, 2), Candle(3_000, 3), Candle(4_000, 4));
        CheckChanged(true);

        // The hub keeps the history: a new from-time clears the list, and the snapshot from that time fills it.
        _model.FromTime = 2_500;
        CheckChanged(true);
        Assert.That(_model.Count, Is.Zero);
        _executor.ProcessAllPendingTasks();
        CheckChanged(true);
        Assert.Multiple(() =>
        {
            Assert.That(Times(), Is.EqualTo(new long[] { 3_000, 4_000 }));
            Assert.That(_model.GetEvents().Select(candle => candle.EventFlags), Is.All.Zero);
        });

        // A pending transaction waits for its end.
        Publish(Candle(5_000, 5, TxPending));
        CheckChanged(false);
        Assert.That(_model.Count, Is.EqualTo(2));
        Publish(Candle(6_000, 6));
        CheckChanged(true);
        Assert.That(Times(), Is.EqualTo(new long[] { 3_000, 4_000, 5_000, 6_000 }));
    }

    [Test]
    public void TestSubscriptionNeedsSymbolAndFromTime()
    {
        _model.Symbol = Symbol;
        Assert.That(_model.Symbol, Is.EqualTo(Symbol));
        Publish(Candle(2_000, 2));
        CheckChanged(false); // no from-time: not subscribed
        Assert.That(_model.Count, Is.Zero);

        _model.FromTime = 1_000;
        Assert.That(_model.FromTime, Is.EqualTo(1_000));
        Publish(Candle(3_000, 3));
        CheckChanged(true);
        Assert.That(Times(), Is.EqualTo(new long[] { 3_000 }));

        _model.FromTime = long.MaxValue; // unsubscribes and clears the list
        CheckChanged(true);
        Assert.That(_model.Count, Is.Zero);
        Assert.That(_model.Symbol, Is.EqualTo(Symbol));
    }

    [Test]
    public void TestChangeFromTime()
    {
        Subscribe(1_000);
        Publish(Candle(2_000, 2), Candle(3_000, 3));
        CheckChanged(true);
        Assert.That(_model.Count, Is.EqualTo(2));

        // A new from-time is a new subscription: the list is cleared and the events from that time come.
        _model.FromTime = 2_500;
        CheckChanged(true);
        Assert.That(_model.Count, Is.Zero);
        Publish(Candle(4_000, 4));
        CheckChanged(true);
        Assert.That(Times(), Is.EqualTo(new long[] { 3_000, 4_000 }));

        _model.FromTime = 2_500; // the same from-time changes nothing
        CheckChanged(false);
        Assert.That(_model.Count, Is.EqualTo(2));
    }

    [Test]
    public void TestChangeSymbol()
    {
        Subscribe(1_000);
        Publish(Candle(2_000, 2));
        CheckChanged(true);

        const string other = "OTHER{=d}";
        _model.Symbol = other;
        CheckChanged(true);
        Assert.That(_model.Count, Is.Zero);
        Publish(Candle(3_000, 3)); // the old symbol
        _publisher.PublishEvents(Candle(4_000, 4, 0, other));
        _executor.ProcessAllPendingTasks();
        Assert.That(_model.GetEvents().Single().EventSymbol, Is.EqualTo(other));
    }

    [Test]
    public void TestCandleSymbolObject()
    {
        _model.Symbol = CandleSymbol.ValueOf(Symbol);
        _model.FromTime = 1_000;
        Publish(Candle(2_000, 2));
        Assert.That(Times(), Is.EqualTo(new long[] { 2_000 }));
    }

    [Test]
    public void TestClear()
    {
        Subscribe(1_000);
        Publish(Candle(2_000, 2));
        CheckChanged(true);

        _model.Clear();
        CheckChanged(true);
        Assert.Multiple(() =>
        {
            Assert.That(_model.Symbol, Is.Null);
            Assert.That(_model.FromTime, Is.EqualTo(long.MaxValue));
            Assert.That(_model.Count, Is.Zero);
        });
        Publish(Candle(3_000, 3));
        CheckChanged(false);
    }

    [Test]
    public void TestSizeLimitKeepsTheLatestCandles()
    {
        _model.SizeLimit = 2;
        Subscribe(1_000);
        Publish(Candle(2_000, 2), Candle(4_000, 4), Candle(3_000, 3));
        Assert.That(Times(), Is.EqualTo(new long[] { 3_000, 4_000 }));
    }

    private static Candle Candle(long time, double close, int eventFlags = 0, string symbol = Symbol) =>
        new(CandleSymbol.ValueOf(symbol)) { Time = time, Close = close, EventFlags = eventFlags };

    private void Subscribe(long fromTime)
    {
        _model.Symbol = Symbol;
        _model.FromTime = fromTime;
        _executor.ProcessAllPendingTasks();
        _changes = 0;
    }

    private void Publish(params Candle[] candles)
    {
        _publisher.PublishEvents(candles);
        _executor.ProcessAllPendingTasks();
    }

    private List<long> Times() =>
        _model.GetEvents().Select(candle => candle.Time).ToList();

    private void CheckChanged(bool expected)
    {
        Assert.That(_changes > 0, Is.EqualTo(expected), "changed");
        _changes = 0;
    }
}
