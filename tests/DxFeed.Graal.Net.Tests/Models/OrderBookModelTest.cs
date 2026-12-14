// <copyright file="OrderBookModelTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// <see cref="OrderBookModel"/> builds books from orders published to a local hub; the expected books are those of
/// the Java model.
/// </summary>
[TestFixture]
public class OrderBookModelTest
{
    private const string Symbol = "BOOK-TEST";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The time to wait for orders that must not come.
    /// </summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// The time without a change after which the book counts as settled.
    /// </summary>
    private static readonly TimeSpan SettleWindow = TimeSpan.FromMilliseconds(200);

    private DXEndpoint _endpoint = null!;
    private DXPublisher _publisher = null!;
    private OrderBookModel _model = null!;

    /// <summary>
    /// The books of the orders of <see cref="AllScopes"/> for each filter: the buy and the sell prices.
    /// </summary>
    private static IEnumerable<TestCaseData> FilterCases()
    {
        yield return new TestCaseData(OrderBookModelFilter.Composite, new[] { 99.0 }, Array.Empty<double>());
        yield return new TestCaseData(OrderBookModelFilter.Regional, new[] { 98.0 }, new[] { 103.0 });
        yield return new TestCaseData(OrderBookModelFilter.Aggregate, new[] { 97.0 }, Array.Empty<double>());
        yield return new TestCaseData(OrderBookModelFilter.Order, new[] { 101.0, 100.0 }, new[] { 102.0 });
        yield return new TestCaseData(OrderBookModelFilter.CompositeRegional, new[] { 98.0 }, new[] { 103.0 });
        yield return new TestCaseData(
            OrderBookModelFilter.CompositeRegionalAggregate,
            new[] { 98.0, 97.0 },
            new[] { 103.0 });
        yield return new TestCaseData(
            OrderBookModelFilter.All,
            new[] { 101.0, 100.0, 98.0, 97.0 },
            new[] { 102.0, 103.0 });
    }

    [SetUp]
    public void SetUp()
    {
        _endpoint = DXEndpoint.Create(LocalHub);
        _publisher = _endpoint.GetPublisher();
        _model = new OrderBookModel();
    }

    [TearDown]
    public void TearDown()
    {
        _model.Dispose();
        _endpoint.Dispose();
    }

    [Test]
    public void NewModelHasDefaults()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_model.Filter, Is.EqualTo(OrderBookModelFilter.All));
            Assert.That(_model.LotSize, Is.EqualTo(1));
            Assert.That(_model.Symbol, Is.Null);
            Assert.That(_model.GetBuyOrders(), Is.Empty);
            Assert.That(_model.GetSellOrders(), Is.Empty);
        });
    }

    [Test]
    public void ModelRunsOnTheExecutorOfItsQueue()
    {
        using var executor = _model.GetNativeExecutor();
        Assert.That(executor, Is.EqualTo(_model.GetQueueExecutor()));
    }

    [TestCaseSource(nameof(FilterCases))]
    public void FilterChoosesTheOrders(OrderBookModelFilter filter, double[] buyPrices, double[] sellPrices)
    {
        _model.Filter = filter;
        AttachAndPublishUntil(AllScopes(), () => Prices(_model.GetBuyOrders()).SequenceEqual(buyPrices));

        Assert.Multiple(() =>
        {
            Assert.That(_model.Filter, Is.EqualTo(filter));
            Assert.That(Prices(_model.GetBuyOrders()), Is.EqualTo(buyPrices));
            Assert.That(Prices(_model.GetSellOrders()), Is.EqualTo(sellPrices));
        });
    }

    [Test]
    public void FilterChangesTheBookOfReceivedOrders()
    {
        _model.Filter = OrderBookModelFilter.Composite;
        AttachAndPublishUntil(AllScopes(), () => Prices(_model.GetBuyOrders()).SequenceEqual(new[] { 99.0 }));

        // The model keeps the orders of all scopes: the filter only chooses the ones it shows.
        foreach (var data in FilterCases())
        {
            _model.Filter = (OrderBookModelFilter)data.Arguments[0]!;
            Assert.Multiple(() =>
            {
                Assert.That(Prices(_model.GetBuyOrders()), Is.EqualTo(data.Arguments[1]), $"{data.Arguments[0]}");
                Assert.That(Prices(_model.GetSellOrders()), Is.EqualTo(data.Arguments[2]), $"{data.Arguments[0]}");
            });
        }
    }

    [Test]
    public void LotSizeMultipliesTheSizesOfAllButIndividualOrders()
    {
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 4);

        _model.LotSize = 100;

        Assert.Multiple(() =>
        {
            Assert.That(_model.LotSize, Is.EqualTo(100));
            Assert.That(Sizes(_model.GetBuyOrders()), Is.EqualTo(new[] { 5.0, 10.0, 300.0, 600.0 }));
            Assert.That(Sizes(_model.GetSellOrders()), Is.EqualTo(new[] { 7.0, 400.0 }));
        });

        Assert.That(() => _model.LotSize = 0, Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(_model.LotSize, Is.EqualTo(100));
    }

    [Test]
    public void OrdersCarryTheirScopeSideAndSource()
    {
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 4);

        var top = _model.GetBuyOrders()[0];
        Assert.Multiple(() =>
        {
            Assert.That(top.EventSymbol, Is.EqualTo(Symbol));
            Assert.That(top.Scope, Is.EqualTo(Scope.Order));
            Assert.That(top.OrderSide, Is.EqualTo(Side.Buy));
            Assert.That(top.EventSource, Is.EqualTo(OrderSource.NTV));
            Assert.That(_model.GetSellOrders()[0].OrderSide, Is.EqualTo(Side.Sell));
        });
    }

    [Test]
    public void SymbolAndClearEmptyTheBook()
    {
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 4);
        Assert.That(_model.Symbol, Is.EqualTo(Symbol));

        _model.Symbol = null;
        Assert.Multiple(() =>
        {
            Assert.That(_model.Symbol, Is.Null);
            Assert.That(_model.GetBuyOrders(), Is.Empty);
            Assert.That(_model.GetSellOrders(), Is.Empty);
        });

        _model.Symbol = Symbol;
        PublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 4);
        _model.Clear();
        Assert.Multiple(() =>
        {
            Assert.That(_model.Symbol, Is.Null);
            Assert.That(_model.GetBuyOrders(), Is.Empty);
            Assert.That(_model.GetSellOrders(), Is.Empty);
        });
    }

    [Test]
    public void DetachedModelGetsNoOrders()
    {
        _model.Symbol = Symbol;
        _model.Attach(_endpoint.GetFeed());
        _model.Detach(_endpoint.GetFeed());

        _publisher.PublishEvents(AllScopes());

        // A detached model has no subscription, so no event of it can serve as a sentinel.
        Thread.Sleep(Quiet);

        Assert.That(_model.GetBuyOrders(), Is.Empty);
    }

    [Test]
    public void ModelChangedReportsTheChangesOnTheThreadOfTheModel()
    {
        var calls = 0;
        var threads = new HashSet<int>();
        object? sender = null;
        _model.ModelChanged += (s, _) =>
        {
            Interlocked.Increment(ref calls);
            lock (threads)
            {
                threads.Add(Environment.CurrentManagedThreadId);
            }

            sender = s;
        };

        AttachAndPublishUntil(AllScopes(), () => Volatile.Read(ref calls) > 0 && _model.GetBuyOrders().Count == 4);
        Settle();
        Assert.That(sender, Is.SameAs(_model));

        // A change made on another thread reports it before the call returns.
        var before = Volatile.Read(ref calls);
        _model.LotSize = 2;
        Assert.That(Volatile.Read(ref calls), Is.EqualTo(before + 1));
        _model.Filter = OrderBookModelFilter.Order;
        Assert.That(Volatile.Read(ref calls), Is.EqualTo(before + 2));
        _model.Clear();
        Assert.That(Volatile.Read(ref calls), Is.EqualTo(before + 3));

        lock (threads)
        {
            Assert.That(threads, Has.Count.EqualTo(1));
            Assert.That(threads, Does.Not.Contain(Environment.CurrentManagedThreadId));
        }
    }

    [Test]
    public void HandlerMayChangeAndReadTheModel()
    {
        var changed = 0;
        var sizes = new List<double>();
        _model.Filter = OrderBookModelFilter.Composite;
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 1);
        Settle();

        _model.ModelChanged += (_, _) =>
        {
            // The change in the handler raises the event again before it returns.
            if (Interlocked.Exchange(ref changed, 1) == 0)
            {
                _model.LotSize = 3;
            }

            lock (sizes)
            {
                sizes.AddRange(Sizes(_model.GetBuyOrders()));
            }
        };
        _model.LotSize = 2;

        Assert.Multiple(() =>
        {
            lock (sizes)
            {
                Assert.That(sizes, Is.EqualTo(new[] { 6.0, 6.0 }));
            }

            Assert.That(Sizes(_model.GetBuyOrders()), Is.EqualTo(new[] { 6.0 }));
        });
    }

    [Test]
    public void FailingHandlerDoesNotStopTheOthers()
    {
        var calls = 0;
        _model.ModelChanged += (_, _) => throw new InvalidOperationException();
        _model.ModelChanged += (_, _) => Interlocked.Increment(ref calls);
        _model.Filter = OrderBookModelFilter.Composite;
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 1);
        Settle();

        var before = Volatile.Read(ref calls);
        _model.LotSize = 5;

        Assert.That(Volatile.Read(ref calls), Is.EqualTo(before + 1));
    }

    [Test]
    public void RemovedHandlerIsNotCalled()
    {
        var calls = 0;
        EventHandler handler = (_, _) => Interlocked.Increment(ref calls);
        _model.Filter = OrderBookModelFilter.Composite;
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 1);
        _model.ModelChanged += handler;
        _model.ModelChanged -= handler;

        _model.LotSize = 5;

        Assert.That(Volatile.Read(ref calls), Is.Zero);
    }

    [Test]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => _model.Filter = (OrderBookModelFilter)7, Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _model.LotSize = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => _model.Attach(null!), Throws.ArgumentNullException);
            Assert.That(() => _model.Detach(null!), Throws.ArgumentNullException);
        });
    }

    [Test]
    public void DisposedModelThrowsAndIgnoresHandlers()
    {
        _model.Symbol = Symbol;
        _model.Attach(_endpoint.GetFeed());

        _model.Dispose();
        _model.Dispose();
        _model.ModelChanged += (_, _) => { };

        Assert.Multiple(() =>
        {
            Assert.That(() => _model.Filter, Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(() => _model.LotSize = 2, Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(() => _model.Symbol, Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(() => _model.GetBuyOrders(), Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(() => _model.Attach(_endpoint.GetFeed()), Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(() => _model.Clear(), Throws.InstanceOf<ObjectDisposedException>());
        });
    }

    [Test]
    public void HandlerMayDisposeTheModel()
    {
        using var disposed = new ManualResetEventSlim();
        _model.ModelChanged += (_, _) =>
        {
            _model.Dispose();
            disposed.Set();
        };

        _model.Symbol = Symbol;
        _model.Attach(_endpoint.GetFeed());
        var stopwatch = Stopwatch.StartNew();
        while (!disposed.IsSet && stopwatch.Elapsed < Timeout)
        {
            _publisher.PublishEvents(AllScopes());
            disposed.Wait(TimeSpan.FromMilliseconds(50));
        }

        Assert.Multiple(() =>
        {
            Assert.That(disposed.IsSet, Is.True);
            Assert.That(() => _model.GetBuyOrders(), Throws.InstanceOf<ObjectDisposedException>());
        });
    }

    [Test]
    public void ConcurrentCallsAreSerialized()
    {
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 4);

        var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            for (var j = 0; j < 50; ++j)
            {
                _model.LotSize = 1 + ((i + j) % 3);
                Assert.Multiple(() =>
                {
                    Assert.That(_model.GetBuyOrders(), Has.Count.EqualTo(4));
                    Assert.That(_model.GetSellOrders(), Has.Count.EqualTo(2));
                });
            }
        })).ToArray();

        Assert.That(Task.WaitAll(tasks, Timeout), Is.True);
    }

    [Test]
    public void DisposeReleasesTheCallsOfOtherThreads()
    {
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 4);

        var calls = 0;
        var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            // Each call either completes or throws ObjectDisposedException: none waits forever.
            try
            {
                while (true)
                {
                    _model.LotSize = 1 + (i % 3);
                    _model.GetBuyOrders();
                    Interlocked.Increment(ref calls);
                }
            }
            catch (ObjectDisposedException)
            {
            }
        })).ToArray();
        var stopwatch = Stopwatch.StartNew();
        while (Volatile.Read(ref calls) < 100 && stopwatch.Elapsed < Timeout)
        {
            Thread.Sleep(10);
        }

        _model.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(Task.WaitAll(tasks, Timeout), Is.True);
            Assert.That(() => _model.GetBuyOrders(), Throws.InstanceOf<ObjectDisposedException>());
        });
    }

    [Test]
    public void DisposeWaitsForTheRunningHandler()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var blocked = 0;
        _model.Filter = OrderBookModelFilter.Composite;
        AttachAndPublishUntil(AllScopes(), () => _model.GetBuyOrders().Count == 1);
        Settle();
        _model.ModelChanged += (_, _) =>
        {
            if (Interlocked.Exchange(ref blocked, 1) == 0)
            {
                entered.Set();
                release.Wait(Timeout);
            }
        };

        var change = Task.Run(() => _model.LotSize = 2);
        Assert.That(entered.Wait(Timeout), Is.True);
        var dispose = Task.Run(() => _model.Dispose());

        Assert.Multiple(() =>
        {
            Assert.That(dispose.Wait(TimeSpan.FromMilliseconds(200)), Is.False);
            release.Set();
            Assert.That(Task.WaitAll(new[] { change, dispose }, Timeout), Is.True);
        });
    }

    /// <summary>
    /// The orders of every scope: individual orders on both sides, a composite buy order, regional orders of two
    /// exchanges and an aggregate buy order of a third exchange.
    /// </summary>
    private static Order[] AllScopes() =>
        new[]
        {
            NewOrder(OrderSource.NTV, Scope.Order, Side.Buy, 1, 100, 10),
            NewOrder(OrderSource.NTV, Scope.Order, Side.Buy, 2, 101, 5),
            NewOrder(OrderSource.NTV, Scope.Order, Side.Sell, 3, 102, 7),
            NewOrder(OrderSource.DEFAULT, Scope.Composite, Side.Buy, 4, 99, 2),
            NewOrder(OrderSource.DEFAULT, Scope.Regional, Side.Buy, 5, 98, 3, 'Q'),
            NewOrder(OrderSource.DEFAULT, Scope.Regional, Side.Sell, 6, 103, 4, 'Z'),
            NewOrder(OrderSource.DEFAULT, Scope.Aggregate, Side.Buy, 7, 97, 6, 'K', "MMID"),
        };

    private static Order NewOrder(
        OrderSource source,
        Scope scope,
        Side side,
        long index,
        double price,
        double size,
        char exchange = '\0',
        string? marketMaker = null) =>
        new(Symbol)
        {
            // The index holds the source in its high bits: set the source after it.
            Index = index,
            EventSource = source,
            Scope = scope,
            OrderSide = side,
            Price = price,
            Size = size,
            ExchangeCode = exchange,
            MarketMaker = marketMaker,
        };

    private static double[] Prices(List<Order> orders) =>
        orders.Select(order => order.Price).ToArray();

    private static double[] Sizes(List<Order> orders) =>
        orders.Select(order => order.Size).ToArray();

    /// <summary>
    /// Waits until the model raised no <see cref="OrderBookModel.ModelChanged"/> for a while: the orders published
    /// last may still be on their way when the book is done.
    /// </summary>
    private void Settle()
    {
        var calls = 0;
        EventHandler handler = (_, _) => Interlocked.Increment(ref calls);
        _model.ModelChanged += handler;
        var stopwatch = Stopwatch.StartNew();
        int last;
        do
        {
            last = Volatile.Read(ref calls);
            Thread.Sleep(SettleWindow);
        }
        while (Volatile.Read(ref calls) != last && stopwatch.Elapsed < Timeout);

        _model.ModelChanged -= handler;
    }

    private void AttachAndPublishUntil(Order[] orders, Func<bool> done)
    {
        _model.Symbol = Symbol;
        _model.Attach(_endpoint.GetFeed());
        PublishUntil(orders, done);
    }

    /// <summary>
    /// Publishes the orders until the book is done: the orders published before the subscription of the model
    /// reaches the hub are lost.
    /// </summary>
    private void PublishUntil(Order[] orders, Func<bool> done)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            _publisher.PublishEvents(orders);
            Thread.Sleep(20);
            if (done())
            {
                return;
            }

            if (stopwatch.Elapsed > Timeout)
            {
                Assert.Fail(
                    $"The book did not arrive: buy [{string.Join(", ", Prices(_model.GetBuyOrders()))}], " +
                    $"sell [{string.Join(", ", Prices(_model.GetSellOrders()))}]");
            }
        }
    }
}
