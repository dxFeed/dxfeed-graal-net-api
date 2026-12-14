// <copyright file="IndexedEventModelTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Models;
using DxFeed.Graal.Net.Native.Executors;
using static DxFeed.Graal.Net.Events.EventFlags;

namespace DxFeed.Graal.Net.Tests.Models;

/// <summary>
/// The cases of the Java <c>IndexedEventModelTest</c> and more, through a local hub with published orders.
/// </summary>
[TestFixture]
public class IndexedEventModelTest
{
    private const string Symbol = "INDEX-TEST";

    /// <summary>
    /// The time a delivery thread needs to reach the lock of the model. A thread that waits for the private lock cannot
    /// be observed; a later delivery makes the test check less, not fail.
    /// </summary>
    private static readonly TimeSpan DeliveryReachesTheLock = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long a handler holds its call, so that the dispose comes during the call.
    /// </summary>
    private static readonly TimeSpan HeldCall = TimeSpan.FromMilliseconds(300);

    private InPlaceExecutor _executor = null!;
    private DXEndpoint _endpoint = null!;
    private DXPublisher _publisher = null!;
    private IndexedEventModel<Order> _model = null!;
    private int _changes;
    private IReadOnlyList<Order>? _lastChange;

    [SetUp]
    public void SetUp()
    {
        _executor = InPlaceExecutor.Create();
        _endpoint = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.LocalHub).WithExecutor(_executor).Build();
        _publisher = _endpoint.GetPublisher();
        _model = new IndexedEventModel<Order> { Symbol = Symbol };
        _model.EventsChanged += OnEventsChanged;
        _model.Attach(_endpoint.GetFeed());
        _changes = 0;
        _lastChange = null;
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
        using var model = new IndexedEventModel<Order>();
        Assert.Multiple(() =>
        {
            Assert.That(model.Symbol, Is.Null);
            Assert.That(model.Source, Is.Null);
            Assert.That(model.SizeLimit, Is.EqualTo(int.MaxValue));
            Assert.That(model.Count, Is.Zero);
            Assert.That(model.GetEvents(), Is.Empty);
            Assert.That(model.IsDisposed, Is.False);
            Assert.Throws<ArgumentNullException>(() => _ = new IndexedEventModel<Order>(null!));
            Assert.Throws<ArgumentNullException>(() => model.Attach(null!));
            Assert.Throws<ArgumentNullException>(() => model.Detach(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => model.SizeLimit = -1);
        });
    }

    [Test]
    public void TestSimple()
    {
        CheckSize(0);

        Publish(1, 12.34, 0);
        CheckChanged(true);
        CheckSize(1);
        Check(0, 1, 12.34);

        Publish(2, 56.78, 0);
        CheckChanged(true);
        CheckSize(2);
        Check(0, 1, 12.34);
        Check(1, 2, 56.78);

        Publish(1, 12.34, RemoveEvent);
        CheckChanged(true);
        CheckSize(1);
        Check(0, 2, 56.78);

        Publish(2, 56.78, RemoveEvent);
        CheckChanged(true);
        CheckSize(0);
    }

    [Test]
    public void TestUpdateReplacesTheEventWithTheSameIndex()
    {
        Publish(1, 12.34, 0);
        Publish(1, 43.21, 0);
        CheckChanged(true);
        CheckSize(1);
        Check(0, 1, 43.21);
    }

    [Test]
    public void TestRemovalOfAMissingEventChangesNothing()
    {
        Publish(1, 12.34, RemoveEvent);
        CheckChanged(false);
        CheckSize(0);
    }

    [Test]
    public void TestDisposeEmpty()
    {
        CheckSize(0);
        _model.Dispose();
        Assert.That(_model.IsDisposed, Is.True);
        _model.Dispose(); // a second call does nothing
    }

    [Test]
    public void TestDisposeEmptyAfterWork()
    {
        Publish(1, 12.34, 0);
        Publish(2, 56.78, 0);
        CheckChanged(true);
        CheckSize(2);
        Publish(1, 12.34, RemoveEvent);
        Publish(2, 56.78, RemoveEvent);
        CheckChanged(true);
        CheckSize(0);

        _model.Dispose();
    }

    [Test]
    public void TestDisposeNonEmpty()
    {
        Publish(1, 12.34, 0);
        Publish(2, 56.78, 0);
        CheckChanged(true);
        CheckSize(2);

        _model.Dispose();
    }

    [Test]
    public void TestDisposeAbruptly()
    {
        Publish(1, 12.34, 0);
        CheckChanged(true);
        var events = _model.GetEvents();

        _model.Dispose();

        // Emulate stale events processing: the disposed model neither changes nor notifies.
        Publish(2, 56.78, 0);
        CheckChanged(false);
        Assert.That(events, Has.Count.EqualTo(1));
        CheckOrder(events[0], 1, 12.34);
        CheckSize(1); // the list keeps its last events

        // A disposed model keeps its list and ignores new symbols, feeds and handlers.
        _model.Symbol = "OTHER";
        _model.Attach(_endpoint.GetFeed());
        _model.EventsChanged += OnEventsChanged;
        Publish(3, 1.0, 0);
        CheckChanged(false);
        CheckSize(1);
    }

    [Test]
    public void TestSnapshot()
    {
        Publish(1, 12.34, SnapshotBegin);
        CheckChanged(false);
        CheckSize(0); // not processed yet

        Publish(0, 34.12, SnapshotEnd);
        CheckChanged(true);
        CheckSize(2);
        Check(0, 0, 34.12);
        Check(1, 1, 12.34);
    }

    [Test]
    public void TestSnapshotSnip()
    {
        Publish(5, 56.78, 0); // replaced by the snapshot
        CheckChanged(true);
        Publish(1, 12.34, SnapshotBegin);
        Publish(0, 34.12, SnapshotSnip);
        CheckChanged(true);
        CheckSize(2);
        Check(0, 0, 34.12);
        Check(1, 1, 12.34);
    }

    [Test]
    public void TestSnapshotEndWithoutBeginIsAnUpdate()
    {
        Publish(1, 12.34, 0);
        CheckChanged(true);
        Publish(0, 34.12, SnapshotEnd); // no snapshot began: the order is added and the others stay
        CheckChanged(true);
        CheckSize(2);
        Check(0, 0, 34.12);
        Check(1, 1, 12.34);
    }

    [Test]
    public void TestTx()
    {
        Publish(0, 12.34, SnapshotBegin | SnapshotEnd);
        CheckChanged(true);
        CheckSize(1);
        Check(0, 0, 12.34);

        Publish(0, 34.12, TxPending);
        CheckChanged(false); // not processed yet
        CheckSize(1);
        Check(0, 0, 12.34); // the old order

        Publish(1, 56.78, 0);
        CheckChanged(true);
        CheckSize(2);
        Check(0, 0, 34.12); // the new order
        Check(1, 1, 56.78);
    }

    [Test]
    public void TestSnapshotClean()
    {
        Publish(2, 12.34, SnapshotBegin);
        Publish(1, 23.45, 0);
        Publish(0, 34.56, SnapshotEnd);
        CheckChanged(true);
        CheckSize(3);
        Check(0, 0, 34.56);
        Check(1, 1, 23.45);
        Check(2, 2, 12.34);

        Publish(0, 0, SnapshotBegin | SnapshotEnd | RemoveEvent);
        CheckChanged(true);
        CheckSize(0);
    }

    [Test]
    public void TestSnapshotAfterReconnect()
    {
        Publish(2, 12.34, SnapshotBegin);
        Publish(1, 23.45, 0);
        Publish(0, 34.56, SnapshotEnd);
        CheckChanged(true);
        CheckSize(3);

        // A reconnect sends a new snapshot: until it ends, the list keeps the old events, then it replaces them.
        Publish(3, 45.67, SnapshotBegin);
        CheckChanged(false);
        CheckSize(3);
        Publish(0, 56.78, SnapshotEnd);
        CheckChanged(true);
        CheckSize(2);
        Check(0, 0, 56.78);
        Check(1, 3, 45.67);

        // An interrupted snapshot is dropped by the next one.
        Publish(5, 1.0, SnapshotBegin);
        Publish(4, 2.0, SnapshotBegin);
        Publish(0, 3.0, SnapshotEnd);
        CheckChanged(true);
        CheckSize(2);
        Check(0, 0, 3.0);
        Check(1, 4, 2.0);
    }

    [Test]
    public void TestGrow()
    {
        const int n = 100;
        for (var i = 0; i < n; i++)
        {
            var index = n - i - 1;
            Publish(index, index * 100.0, i == 0 ? SnapshotBegin : i == n - 1 ? SnapshotEnd : 0, process: false);
        }

        _executor.ProcessAllPendingTasks();
        CheckChanged(true);
        CheckSize(n);
        for (var i = 0; i < n; i++)
        {
            Check(i, i, i * 100.0);
        }
    }

    [Test]
    public void TestStoredEventsHaveNoFlags()
    {
        Publish(1, 12.34, SnapshotBegin);
        Publish(0, 34.12, SnapshotEnd);
        Assert.That(_model.GetEvents().Select(order => order.EventFlags), Is.All.Zero);
    }

    [Test]
    public void TestEventsChangedCarriesTheList()
    {
        Publish(2, 56.78, 0);
        Publish(1, 12.34, 0);
        Assert.That(_lastChange, Is.Not.Null);
        Assert.That(_lastChange!.Select(order => order.Index), Is.EqualTo(new long[] { 1, 2 }));

        // The arguments are a copy.
        Publish(3, 1.0, 0);
        Assert.That(_lastChange, Has.Count.EqualTo(3));
    }

    [Test]
    public void TestLeftoversOfThePreviousSymbolAreIgnored()
    {
        Publish(1, 12.34, 0, process: false); // the notification waits in the executor
        _model.Symbol = "OTHER";
        _executor.ProcessAllPendingTasks();
        CheckChanged(false);
        CheckSize(0);

        _publisher.PublishEvents(CreateOrder(1, 12.34, 0, OrderSource.DEFAULT, "OTHER"));
        _executor.ProcessAllPendingTasks();
        CheckChanged(true);
        Assert.That(_model.GetEvents().Single().EventSymbol, Is.EqualTo("OTHER"));
    }

    [Test]
    public void TestChangeSymbol()
    {
        Publish(1, 12.34, 0);
        Publish(2, 56.78, TxPending); // a pending transaction of the old symbol
        CheckChanged(true);
        CheckSize(1);

        _model.Symbol = "OTHER";
        Assert.That(_model.Symbol, Is.EqualTo("OTHER"));
        CheckChanged(true); // a new symbol clears the list
        Assert.That(_lastChange, Is.Empty);
        CheckSize(0);

        _publisher.PublishEvents(CreateOrder(3, 1.0, 0, OrderSource.DEFAULT, "OTHER"));
        Publish(4, 2.0, 0); // the old symbol is not subscribed anymore
        CheckChanged(true);
        CheckSize(1);
        Assert.That(_model.GetEvents().Single().Index, Is.EqualTo(3));

        _model.Symbol = "OTHER"; // the same symbol changes nothing
        CheckChanged(false);
        CheckSize(1);

        _model.Clear();
        Assert.That(_model.Symbol, Is.Null);
        CheckChanged(true);
        CheckSize(0);
        _publisher.PublishEvents(CreateOrder(5, 1.0, 0, OrderSource.DEFAULT, "OTHER"));
        _executor.ProcessAllPendingTasks();
        CheckChanged(false);
    }

    [Test]
    public void TestOrderBySourceAndIndex()
    {
        Publish(3, 3.0, 0, OrderSource.NTV);
        Publish(9, 9.0, 0, OrderSource.DEFAULT);
        Publish(1, 1.0, 0, OrderSource.NTV);
        Publish(2, 2.0, 0, OrderSource.DEX);
        var keys = _model.GetEvents().Select(order => (order.EventSource.Id, order.Index & 0xFFFFFFFF)).ToList();
        var expected = new[]
            {
                (OrderSource.DEFAULT.Id, 9L), (OrderSource.NTV.Id, 1L), (OrderSource.NTV.Id, 3L),
                (OrderSource.DEX.Id, 2L),
            }
            .OrderBy(key => key.Item1)
            .ToList();
        Assert.That(keys, Is.EqualTo(expected));

        // A snapshot of one source keeps the events of the others.
        Publish(0, 5.0, SnapshotBegin | SnapshotEnd, OrderSource.NTV);
        keys = _model.GetEvents().Select(order => (order.EventSource.Id, order.Index & 0xFFFFFFFF)).ToList();
        expected = new[] { (OrderSource.DEFAULT.Id, 9L), (OrderSource.NTV.Id, 0L), (OrderSource.DEX.Id, 2L) }
            .OrderBy(key => key.Item1)
            .ToList();
        Assert.That(keys, Is.EqualTo(expected));
    }

    [Test]
    public void TestChangeSource()
    {
        _model.Source = OrderSource.NTV;
        Assert.That(_model.Source, Is.EqualTo(OrderSource.NTV));
        Publish(1, 1.0, 0, OrderSource.NTV);
        Publish(2, 2.0, 0, OrderSource.DEX);
        CheckChanged(true);
        Assert.That(_model.GetEvents().Single().EventSource, Is.EqualTo(OrderSource.NTV));

        _model.Source = OrderSource.DEX;
        CheckChanged(true); // a new source clears the list
        CheckSize(0);
        Publish(3, 3.0, 0, OrderSource.NTV);
        Publish(4, 4.0, 0, OrderSource.DEX);
        CheckChanged(true);
        Assert.That(_model.GetEvents().Single().EventSource, Is.EqualTo(OrderSource.DEX));

        _model.Source = null; // all sources
        CheckChanged(true);
        Publish(5, 5.0, 0, OrderSource.NTV);
        Publish(6, 6.0, 0, OrderSource.DEX);
        CheckSize(2);
    }

    [Test]
    public void TestLeftoversOfThePreviousSourceAreIgnored()
    {
        Publish(1, 1.0, 0, OrderSource.NTV, process: false); // all sources yet; delivered after the change, if at all
        _model.Source = OrderSource.DEX;
        _executor.ProcessAllPendingTasks();
        CheckChanged(false);
        CheckSize(0);

        Publish(2, 2.0, 0, OrderSource.DEX);
        CheckChanged(true);
        Assert.That(_model.GetEvents().Single().EventSource, Is.EqualTo(OrderSource.DEX));
    }

    [Test]
    public void TestSizeLimit()
    {
        for (var i = 0; i < 5; i++)
        {
            Publish(i, i, 0, process: false);
        }

        _executor.ProcessAllPendingTasks();
        CheckChanged(true);
        CheckSize(5);

        _model.SizeLimit = 3;
        Assert.That(_model.SizeLimit, Is.EqualTo(3));
        CheckChanged(true);
        CheckSize(3);
        Check(0, 2, 2);

        _model.SizeLimit = 10; // a larger limit changes nothing
        CheckChanged(false);

        _model.SizeLimit = 3;
        Publish(1, 1, 0); // the new first event is dropped at once
        CheckSize(3);
        Check(0, 2, 2);
        Publish(9, 9, 0);
        CheckSize(3);
        Check(0, 3, 3);
        Check(2, 9, 9);
    }

    [Test]
    public void TestDetachAndAttach()
    {
        Publish(1, 1.0, 0);
        CheckSize(1);
        _model.Detach(_endpoint.GetFeed());
        Publish(2, 2.0, 0);
        CheckChanged(true);
        CheckSize(1); // the model keeps its events and receives nothing
        _model.Attach(_endpoint.GetFeed());
        Publish(3, 3.0, 0);
        CheckSize(2);
    }

    [Test]
    public void TestModelAttachedByTheConstructor()
    {
        using var model = new IndexedEventModel<Order>(_endpoint.GetFeed()) { Symbol = Symbol };
        Publish(1, 1.0, 0);
        Assert.That(model.Count, Is.EqualTo(1));
    }

    [Test]
    public void TestHandlerMayReadTheModel()
    {
        var counts = new List<int>();
        _model.EventsChanged += (sender, _) => counts.Add(((IndexedEventModel<Order>)sender!).Count);
        Publish(1, 1.0, 0);
        Publish(2, 2.0, 0);
        Assert.That(counts, Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void TestDisposeFromAHandlerWhileEventsAreDelivered()
    {
        Publish(1, 1.0, 0);
        CheckChanged(true);

        // The handler runs under the lock of the model on the thread that sets the size limit, while another thread
        // delivers an event and waits for that lock: disposing must not wait for that delivery.
        Thread? delivery = null;
        _model.EventsChanged += (_, _) =>
        {
            if (delivery != null)
            {
                return;
            }

            delivery = new Thread(() => Publish(2, 2.0, 0));
            delivery.Start();
            Thread.Sleep(DeliveryReachesTheLock);
            _model.Dispose();
        };
        var setter = Task.Run(() => _model.SizeLimit = 0);
        Assert.Multiple(() =>
        {
            Assert.That(setter.Wait(TimeSpan.FromSeconds(10)), Is.True, "the setter returned");
            Assert.That(delivery!.Join(TimeSpan.FromSeconds(10)), Is.True, "the delivery ended");
            Assert.That(_model.IsDisposed, Is.True);
        });
        CheckSize(0);
    }

    [Test]
    public void TestHandlerMayWaitForAReader()
    {
        var read = new List<bool>();
        _model.EventsChanged += (_, _) =>
        {
            var reader = Task.Run(() => _model.GetEvents().Count + _model.Count);
            read.Add(reader.Wait(TimeSpan.FromSeconds(5)));
        };
        Publish(1, 1.0, 0);
        Assert.That(read, Is.EqualTo(new[] { true }), "the reader did not wait for the handler");
    }

    [Test]
    public void TestHandlerMayWaitForAWriter()
    {
        var counts = new List<int>();
        var written = new List<bool>();
        _model.EventsChanged += (_, args) =>
        {
            counts.Add(args.Events.Count);
            if (counts.Count == 1)
            {
                var writer = Task.Run(() => _model.SizeLimit = 0);
                written.Add(writer.Wait(TimeSpan.FromSeconds(5)));
            }
        };
        Publish(1, 1.0, 0);
        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(new[] { true }), "the writer did not wait for the handler");
            Assert.That(counts, Is.EqualTo(new[] { 1, 0 }), "the change of the writer is reported after the handler");
        });
    }

    [Test]
    public void TestHandlerThatChangesTheModelGetsTheNextCallAfterItReturns()
    {
        var calls = new List<(int Depth, int Count)>();
        var depth = 0;
        _model.EventsChanged += (_, args) =>
        {
            calls.Add((++depth, args.Events.Count));
            if (calls.Count == 1)
            {
                _model.SizeLimit = 0;
            }

            --depth;
        };
        Publish(1, 1.0, 0);
        Assert.That(calls, Is.EqualTo(new[] { (1, 1), (1, 0) }));
    }

    [Test]
    public void TestHandlersAreNeverConcurrentAndFollowTheChanges()
    {
        const int eventCount = 300;
        var active = 0;
        var overlaps = 0;
        var outOfOrder = 0;
        long lastIndex = -1;
        IReadOnlyList<Order>? last = null;
        _model.EventsChanged += (_, args) =>
        {
            if (Interlocked.Increment(ref active) != 1)
            {
                Interlocked.Increment(ref overlaps);
            }

            var index = args.Events.Count == 0 ? -1 : args.Events.Max(e => e.Index & 0xFFFFFFFF);
            if (index < lastIndex)
            {
                Interlocked.Increment(ref outOfOrder);
            }

            lastIndex = Math.Max(lastIndex, index);
            last = args.Events;
            Thread.SpinWait(1000);
            Interlocked.Decrement(ref active);
        };

        using var stop = new CancellationTokenSource();
        var limiter = Task.Run(() =>
        {
            for (var i = 0; !stop.IsCancellationRequested; ++i)
            {
                _model.SizeLimit = i % 2 == 0 ? 10 : int.MaxValue;
            }
        });
        for (var i = 1; i <= eventCount; ++i)
        {
            Publish(i, i, 0);
        }

        stop.Cancel();
        Assert.That(limiter.Wait(TimeSpan.FromSeconds(10)), Is.True, "the size limit thread ended");
        _model.SizeLimit = 10;
        Assert.Multiple(() =>
        {
            Assert.That(overlaps, Is.Zero, "concurrent calls");
            Assert.That(outOfOrder, Is.Zero, "calls out of order");
            Assert.That(lastIndex, Is.EqualTo(eventCount), "the last event was reported");
            Assert.That(last, Is.EqualTo(_model.GetEvents()), "the last call carries the final list");
        });
    }

    [Test]
    public void TestExceptionOfAHandlerReachesTheThreadThatChangedTheModel()
    {
        Publish(1, 1.0, 0);
        CheckChanged(true);
        EventHandler<EventModelChangedEventArgs<Order>> thrower = (_, _) => throw new InvalidOperationException();
        _model.EventsChanged += thrower;
        Assert.Throws<InvalidOperationException>(() => _model.SizeLimit = 0);
        CheckChanged(true);

        // The failed call leaves no state behind: the next change is reported.
        _model.EventsChanged -= thrower;
        _model.SizeLimit = int.MaxValue;
        Publish(2, 2.0, 0);
        CheckChanged(true);
        CheckSize(1);
    }

    [Test]
    public void TestExceptionOfAHandlerDoesNotStrandTheChangesOfOtherThreads()
    {
        Publish(1, 1.0, 0);
        Publish(2, 2.0, 0);
        var counts = new List<int>();
        _model.EventsChanged += (_, args) =>
        {
            counts.Add(args.Events.Count);
            if (counts.Count == 1)
            {
                Assert.That(Task.Run(() => _model.SizeLimit = 0).Wait(TimeSpan.FromSeconds(5)), Is.True);
                throw new InvalidOperationException();
            }
        };
        Assert.Throws<InvalidOperationException>(() => _model.SizeLimit = 1);
        Assert.That(counts, Is.EqualTo(new[] { 1, 0 }), "the change made during the failed call is reported");
    }

    [Test]
    public void TestDisposeWaitsForAHandlerOnAnotherThread()
    {
        using var started = new ManualResetEventSlim();
        var finished = false;
        _model.EventsChanged += (_, _) =>
        {
            started.Set();
            Thread.Sleep(HeldCall);
            Volatile.Write(ref finished, true);
        };
        var delivery = Task.Run(() => Publish(1, 1.0, 0));
        Assert.That(started.Wait(TimeSpan.FromSeconds(10)), Is.True, "the handler started");
        _model.Dispose();
        var finishedBeforeDispose = Volatile.Read(ref finished);
        Assert.Multiple(() =>
        {
            Assert.That(finishedBeforeDispose, Is.True, "the handler ended before Dispose returned");
            Assert.That(delivery.Wait(TimeSpan.FromSeconds(10)), Is.True, "the delivery ended");
        });
    }

    private static Order CreateOrder(long index, double price, int eventFlags, OrderSource source, string symbol) =>
        new(symbol)
        {
            Index = index,
            EventSource = source,
            Price = price,
            Size = 1,
            EventFlags = eventFlags,
            OrderSide = Side.Buy,
        };

    private static void CheckOrder(Order order, long index, double price)
    {
        Assert.Multiple(() =>
        {
            Assert.That(order.EventSymbol, Is.EqualTo(Symbol));
            Assert.That(order.Index & 0xFFFFFFFF, Is.EqualTo(index));
            Assert.That(order.Price, Is.EqualTo(price));
        });
    }

    private void OnEventsChanged(object? sender, EventModelChangedEventArgs<Order> args)
    {
        _changes++;
        _lastChange = args.Events;
    }

    private void Publish(
        long index,
        double price,
        int eventFlags,
        OrderSource? source = null,
        bool process = true,
        string symbol = Symbol)
    {
        _publisher.PublishEvents(CreateOrder(index, price, eventFlags, source ?? OrderSource.DEFAULT, symbol));
        if (process)
        {
            _executor.ProcessAllPendingTasks();
        }
    }

    private void CheckChanged(bool expected)
    {
        Assert.That(_changes > 0, Is.EqualTo(expected), "changed");
        _changes = 0;
    }

    private void CheckSize(int size)
    {
        Assert.That(_model.Count, Is.EqualTo(size), "size");
        Assert.That(_model.GetEvents(), Has.Count.EqualTo(size), "events");
    }

    private void Check(int i, long index, double price) =>
        CheckOrder(_model.GetEvents()[i], index, price);
}
