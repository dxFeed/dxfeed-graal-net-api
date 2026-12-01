// <copyright file="DXFeedTimeSeriesSubscriptionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXFeedTimeSeriesSubscriptionTest
{
    private const string Symbol = "A{=d}";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void NewSubscriptionIsAttachedAndReceivesNothingUntilTheFromTimeIsSet()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateTimeSeriesSubscription(typeof(Candle));

        Assert.Multiple(() =>
        {
            Assert.That(sub.FromTime, Is.EqualTo(long.MaxValue));
            Assert.That(sub.GetFromTime(), Is.EqualTo(long.MaxValue));
            Assert.That(sub.GetEventTypes(), Is.EquivalentTo(new[] { typeof(Candle) }));
            Assert.That(feed.HoldsSubscription(sub), Is.True);
        });
    }

    [Test]
    public void OnlyTheEventsFromTheFromTimeArrive()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(Candle));
        var log = new CandleLog(sub);
        sub.FromTime = 2000;
        sub.AddSymbols(Symbol);

        endpoint.GetPublisher().PublishEvents(NewCandle(1000), NewCandle(2000), NewCandle(3000));
        log.WaitFor(3000);

        Assert.That(log.Times(), Is.EquivalentTo(new[] { 2000L, 3000L }));
    }

    [Test]
    public void ChangingTheFromTimeResubscribesTheSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(Candle));
        var log = new CandleLog(sub);
        sub.FromTime = 5000;
        sub.AddSymbols(Symbol);
        endpoint.GetPublisher().PublishEvents(NewCandle(3000), NewCandle(6000));
        log.WaitFor(6000);
        var beforeChange = log.Times();

        sub.FromTime = 1000;
        endpoint.GetPublisher().PublishEvents(NewCandle(2000));
        log.WaitFor(2000);

        Assert.Multiple(() =>
        {
            Assert.That(beforeChange, Is.EqualTo(new[] { 6000L }), "The candle before the from-time arrived");
            Assert.That(sub.FromTime, Is.EqualTo(1000));
        });
    }

    [Test]
    public void ChangingTheFromTimeRaisesSymbolsAddedWithTheNewTime()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(Candle));
        sub.FromTime = 1000;
        sub.AddSymbols(Symbol, "B");
        var added = new List<object>();
        var removed = new List<object>();
        sub.SymbolsAdded += (_, e) => added.AddRange(e.Symbols);
        sub.SymbolsRemoved += (_, e) => removed.AddRange(e.Symbols);
        added.Clear();

        sub.FromTime = 2000;
        var addedOnChange = added.Select(Describe).ToArray();
        added.Clear();
        sub.FromTime = 2000;

        Assert.Multiple(() =>
        {
            Assert.That(addedOnChange, Is.EquivalentTo(new[] { Symbol + "@2000", "B@2000" }));
            Assert.That(removed, Is.Empty, "The change removes no symbol");
            Assert.That(added, Is.Empty, "Setting the same time raises nothing");
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new object[] { Symbol, "B" }));
        });
    }

    [Test]
    public void SymbolsAddedReportsTheSymbolWithTheCurrentFromTime()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(Candle));
        var added = new List<object>();
        sub.SymbolsAdded += (_, e) => added.AddRange(e.Symbols);
        sub.FromTime = 1000;

        sub.AddSymbols(Symbol);

        Assert.Multiple(() =>
        {
            Assert.That(added, Has.Count.EqualTo(1));
            Assert.That(added[0], Is.TypeOf<TimeSeriesSubscriptionSymbol>());
            Assert.That(((TimeSeriesSubscriptionSymbol)added[0]).EventSymbol, Is.EqualTo(Symbol));
            Assert.That(((TimeSeriesSubscriptionSymbol)added[0]).FromTime, Is.EqualTo(1000));
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new[] { Symbol }), "GetSymbols returns undecorated symbols");
        });
    }

    [Test]
    public void SetFromTimeWithADateTimeOffsetSetsItsMilliseconds()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateTimeSeriesSubscription(typeof(TimeAndSale));
        var time = new DateTimeOffset(2026, 12, 1, 10, 30, 15, 123, TimeSpan.FromHours(3));

        sub.SetFromTime(time);

        Assert.Multiple(() =>
        {
            Assert.That(sub.FromTime, Is.EqualTo(time.ToUnixTimeMilliseconds()));
            Assert.That(sub.FromTime, Is.EqualTo(1796110215123L));
        });

        sub.SetFromTime(42);
        Assert.That(sub.GetFromTime(), Is.EqualTo(42));
    }

    [Test]
    public void SeveralTimeSeriesEventTypesAreAccepted()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateTimeSeriesSubscription(typeof(Candle), typeof(TimeAndSale));
        using var fromList = feed.CreateTimeSeriesSubscription(new List<Type> { typeof(TimeAndSale) });

        Assert.Multiple(() =>
        {
            Assert.That(sub.GetEventTypes(), Is.EquivalentTo(new[] { typeof(Candle), typeof(TimeAndSale) }));
            Assert.That(fromList.GetEventTypes(), Is.EquivalentTo(new[] { typeof(TimeAndSale) }));
            Assert.That(fromList.FromTime, Is.EqualTo(long.MaxValue));
        });
    }

    [Test]
    public void InvalidEventTypesThrowBeforeCreatingASubscription()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => feed.CreateTimeSeriesSubscription(typeof(Quote)));
            Assert.Throws<ArgumentException>(() => feed.CreateTimeSeriesSubscription(typeof(Candle), typeof(Quote)));
            Assert.Throws<ArgumentException>(() => feed.CreateTimeSeriesSubscription());
            Assert.Throws<ArgumentException>(() => feed.CreateTimeSeriesSubscription(typeof(Candle), null!));
            Assert.Throws<ArgumentNullException>(() => feed.CreateTimeSeriesSubscription((Type[])null!));
            Assert.Throws<ArgumentNullException>(() => feed.CreateTimeSeriesSubscription((IEnumerable<Type>)null!));
        });
    }

    [Test]
    public void ClosedSubscriptionKeepsItsFromTimeAndDisposedOneThrows()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var sub = feed.CreateTimeSeriesSubscription(typeof(Candle));
        sub.FromTime = 1000;

        sub.Close();
        sub.FromTime = 2000;

        Assert.Multiple(() =>
        {
            Assert.That(sub.FromTime, Is.EqualTo(2000));
            Assert.That(feed.HoldsSubscription(sub), Is.False);
        });

        sub.Dispose();

        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => _ = sub.FromTime);
            Assert.Throws<ObjectDisposedException>(() => sub.FromTime = 3000);
        });
    }

    private static Candle NewCandle(long time) =>
        new(CandleSymbol.ValueOf(Symbol)) { Time = time, Close = time / 1000.0 };

    private static string Describe(object symbol) =>
        symbol is TimeSeriesSubscriptionSymbol ts ? $"{ts.EventSymbol}@{ts.FromTime}" : $"{symbol}";

    /// <summary>
    /// The times of the received candles, in the order of arrival.
    /// </summary>
    private sealed class CandleLog
    {
        private readonly List<long> _times = new();

        public CandleLog(DXFeedSubscription sub) =>
            sub.AddEventListener(OnEvents);

        public long[] Times()
        {
            lock (_times)
            {
                return _times.ToArray();
            }
        }

        public void WaitFor(long time)
        {
            var deadline = DateTime.UtcNow + Timeout;
            lock (_times)
            {
                while (!_times.Contains(time))
                {
                    var left = deadline - DateTime.UtcNow;
                    Assert.That(left > TimeSpan.Zero && Monitor.Wait(_times, left), Is.True, $"No candle {time}");
                }
            }
        }

        private void OnEvents(IEnumerable<IEventType> events)
        {
            lock (_times)
            {
                _times.AddRange(events.OfType<Candle>().Select(c => c.Time));
                Monitor.PulseAll(_times);
            }
        }
    }
}
