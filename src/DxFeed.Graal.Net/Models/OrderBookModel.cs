// <copyright file="OrderBookModel.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Feed;
using DxFeed.Graal.Net.Native.Models;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// The order book of one symbol, as the Java <c>com.dxfeed.model.market.OrderBookModel</c> builds it from the
/// <see cref="Order"/> events of the symbol: the composite, regional, aggregate and individual orders that the
/// <see cref="Filter"/> chooses, with the sizes of all orders but the individual ones multiplied by the
/// <see cref="LotSize"/>.
///
/// <p>The model applies the snapshots and transactions of the orders, so it only shows a consistent book.
/// The buy orders are sorted from the highest price (the top of the bid side), the sell orders from the lowest
/// price (the top of the offer side). Where an order of a more detailed scope exists, it hides the less detailed
/// one (see <see cref="OrderBookModelFilter"/>).</p>
///
/// <h3>Configuration</h3>
///
/// <p>A new model has the filter <see cref="OrderBookModelFilter.All"/>, the lot size <c>1</c> and no symbol.
/// Set the <see cref="Symbol"/> and <see cref="Attach"/> the model to a <see cref="DXFeed"/> to receive orders.
/// The model raises <see cref="ModelChanged"/> after each change of the book; read the book with
/// <see cref="GetBuyOrders"/> and <see cref="GetSellOrders"/>, which return snapshots.</p>
///
/// <h3>Threads and locks</h3>
///
/// <p>The Java model is not thread-safe, so each model has a thread of its own that runs the work of the
/// model and raises <see cref="ModelChanged"/>: the handlers of one model are never called concurrently.
/// The members of this class may be called from any thread and from a handler: a call from another thread
/// passes its work to the thread of the model and waits for it. So a handler must not block: while it runs, the
/// model neither changes nor answers the other threads, and a handler that waits for a thread that calls the
/// model deadlocks. The changes made by <see cref="Symbol"/>, <see cref="Filter"/>, <see cref="LotSize"/> and
/// <see cref="Clear"/> raise <see cref="ModelChanged"/> before the call returns.</p>
///
/// <h3>Resource management</h3>
///
/// <p>An attached model is kept by the feed, and its thread keeps it alive: <see cref="Dispose"/> it when it is
/// no longer needed. A disposed model is detached from all feeds, raises no more events and throws
/// <see cref="ObjectDisposedException"/> from its members.</p>
/// </summary>
public sealed class OrderBookModel : IDisposable
{
    /// <summary>
    /// The first and the longest pause of the thread of the model after a poll that failed, in milliseconds.
    /// </summary>
    private const int MinPollErrorDelay = 10;
    private const int MaxPollErrorDelay = 1000;

    private readonly object _syncRoot = new();
    private readonly Queue<Operation> _operations = new();
    private readonly OrderBookModelHandle _model;
    private readonly EventQueueHandle _queue;
    private readonly ExecutorHandle _executor;
    private readonly OrderBookModelListenerHandle _listener;
    private readonly Thread _driver;

    private EventHandler? _modelChanged;
    private volatile bool _disposed;
    private volatile bool _cleanupOnDriver;
    private bool _stopped;

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderBookModel"/> class with the filter
    /// <see cref="OrderBookModelFilter.All"/>, the lot size <c>1</c> and no symbol, not attached to a feed.
    /// It starts the thread of the model.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native model cannot be created.</exception>
    public OrderBookModel()
    {
        _model = OrderBookModelHandle.Create();
        EventQueueHandle? queue = null;
        ExecutorHandle? executor = null;
        OrderBookModelListenerHandle? listener = null;
        try
        {
            queue = EventQueueHandle.CreateShared();
            executor = queue.GetExecutor();
            _model.SetExecutor(executor);
            listener = OrderBookModelListenerHandle.Create(OnModelChanged);
            _model.AddListener(listener);
            _queue = queue;
            _executor = executor;
            _listener = listener;
            _driver = new Thread(Drive) { IsBackground = true, Name = nameof(OrderBookModel) };
            _driver.Start();
        }
        catch (Exception)
        {
            TryCall(() => _model.CloseModel());
            listener?.Dispose();
            _model.Dispose();
            executor?.Dispose();
            queue?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Occurs after the book of the model has changed; the sender is the model. The handlers run on the thread of the
    /// model, also when a change made on it by <see cref="Symbol"/>, <see cref="Filter"/>, <see cref="LotSize"/> or
    /// <see cref="Clear"/> raises the event. An exception that a handler throws is written to
    /// <see cref="Console.Error"/> by its type and does not stop the other handlers. A handler added to a disposed
    /// model is ignored.
    /// </summary>
    public event EventHandler? ModelChanged
    {
        add
        {
            lock (_syncRoot)
            {
                if (!_disposed)
                {
                    _modelChanged += value;
                }
            }
        }

        remove
        {
            lock (_syncRoot)
            {
                _modelChanged -= value;
            }
        }
    }

    /// <summary>
    /// Gets or sets the filter that chooses the orders of the book. Setting it raises <see cref="ModelChanged"/> if
    /// the book changes.
    /// <p>The model keeps the orders that the filter does not show, so a new filter shows them at once. But, as in
    /// Java, an order that a more detailed order hid may be gone: for example, after
    /// <see cref="OrderBookModelFilter.All"/> hid a composite order, <see cref="OrderBookModelFilter.Composite"/>
    /// may show no order.</p>
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">If the value is not a member of the enumeration.</exception>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public OrderBookModelFilter Filter
    {
        get => Invoke(() => (OrderBookModelFilter)_model.GetFilter());
        set
        {
            if (value < OrderBookModelFilter.Composite || value > OrderBookModelFilter.All)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown order book model filter.");
            }

            Invoke(() => _model.SetFilter((int)value));
        }
    }

    /// <summary>
    /// Gets or sets the lot size: the sizes of the composite, regional and aggregate orders are multiplied by it,
    /// the sizes of the individual orders are not. The default is <c>1</c>. Setting it raises
    /// <see cref="ModelChanged"/> if the book changes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">If the value is less than <c>1</c>.</exception>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public int LotSize
    {
        get => Invoke(() => _model.GetLotSize());
        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The lot size must be 1 or greater.");
            }

            Invoke(() => _model.SetLotSize(value));
        }
    }

    /// <summary>
    /// Gets or sets the symbol of the book. <c>null</c>, the default, leaves the model without a symbol and empties
    /// the book. Setting it raises <see cref="ModelChanged"/> if the book changes.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public string? Symbol
    {
        get => Invoke(() => _model.GetSymbol());
        set => Invoke(() => _model.SetSymbol(value));
    }

    /// <summary>
    /// Attaches the model to the feed: the model subscribes to the orders of its symbol on the feed.
    /// The feed keeps the attached model until it is detached or disposed.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public void Attach(DXFeed feed)
    {
        if (feed == null)
        {
            throw new ArgumentNullException(nameof(feed));
        }

        Invoke(() =>
        {
            unsafe
            {
                _model.Attach(feed.GetNative().GetHandle());
            }
        });
    }

    /// <summary>
    /// Detaches the model from the feed. Detaching from a feed that the model is not attached to does nothing.
    /// </summary>
    /// <param name="feed">The feed.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="feed"/> is <c>null</c>.</exception>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public void Detach(DXFeed feed)
    {
        if (feed == null)
        {
            throw new ArgumentNullException(nameof(feed));
        }

        Invoke(() =>
        {
            unsafe
            {
                _model.Detach(feed.GetNative().GetHandle());
            }
        });
    }

    /// <summary>
    /// Removes the symbol and, with it, the orders of the model, as setting <see cref="Symbol"/> to <c>null</c> does.
    /// </summary>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public void Clear() =>
        Invoke(() => _model.Clear());

    /// <summary>
    /// Returns a snapshot of the buy orders (the bid side), from the highest price.
    /// A later change of the book does not change it.
    /// </summary>
    /// <returns>The new list of the buy orders; empty if the book has none.</returns>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public List<Order> GetBuyOrders() =>
        Invoke(() =>
        {
            using var list = _model.GetBuyOrders();
            return list.ToList<Order>();
        });

    /// <summary>
    /// Returns a snapshot of the sell orders (the offer side), from the lowest price.
    /// A later change of the book does not change it.
    /// </summary>
    /// <returns>The new list of the sell orders; empty if the book has none.</returns>
    /// <exception cref="ObjectDisposedException">If the model is disposed.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public List<Order> GetSellOrders() =>
        Invoke(() =>
        {
            using var list = _model.GetSellOrders();
            return list.ToList<Order>();
        });

    /// <summary>
    /// Closes the model: it is detached from all feeds, raises no more <see cref="ModelChanged"/> events and stops
    /// its thread. Called from another thread, it waits until a running handler returns. Later calls do nothing.
    /// </summary>
    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _modelChanged = null;
        }

        try
        {
            Invoke(() => _model.CloseModel(), false);
        }
        catch (ObjectDisposedException)
        {
            // The queue was closed (the SDK shut down): the model runs its work at once, on any thread.
            TryCall(() => _model.CloseModel());
        }
        catch (Exception e)
        {
            WriteError("Exception when an order book model is closed", e);
        }

        if (Thread.CurrentThread == _driver)
        {
            // The thread of the model releases it once the poll in progress returns.
            _cleanupOnDriver = true;
            TryCall(() => _queue.CloseQueue());
            return;
        }

        TryCall(() => _queue.CloseQueue());
        _driver.Join();
        Cleanup();
    }

    /// <summary>
    /// Returns the executor of the native model, for the tests.
    /// </summary>
    /// <returns>The executor, or <c>null</c> if the model uses the executor of the feed.</returns>
    internal ExecutorHandle? GetNativeExecutor() =>
        Invoke(() => _model.GetExecutor());

    /// <summary>
    /// Returns the executor of the queue of the model, for the tests.
    /// </summary>
    /// <returns>The executor of the queue.</returns>
    internal ExecutorHandle GetQueueExecutor() =>
        _executor;

    private static void TryCall(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            WriteError("Exception in an order book model", e);
        }
    }

    private static void WriteError(string what, Exception e) =>

        // ToDo Add log entry.
        Console.Error.WriteLine($"{what}: {e.GetType().FullName}");

    private T Invoke<T>(Func<T> function, bool checkDisposed = true)
    {
        var result = default(T)!;
        Invoke(
            () =>
            {
                result = function();
            },
            checkDisposed);
        return result;
    }

    private void Invoke(Action action, bool checkDisposed = true)
    {
        if (checkDisposed)
        {
            ThrowIfDisposed();
        }

        if (Thread.CurrentThread == _driver)
        {
            action();
            return;
        }

        var operation = new Operation(() =>
        {
            // The model may have been closed while the operation waited for its thread.
            if (checkDisposed)
            {
                ThrowIfDisposed();
            }

            action();
        });
        lock (_operations)
        {
            if (_stopped)
            {
                throw Stopped();
            }

            _operations.Enqueue(operation);
        }

        try
        {
            _queue.WakeUp();
        }
        catch (Exception)
        {
            if (Withdraw(operation))
            {
                throw;
            }
        }

        operation.WaitAndRethrow();
    }

    private bool Withdraw(Operation operation)
    {
        lock (_operations)
        {
            var count = _operations.Count;
            var found = false;
            for (var i = 0; i < count; ++i)
            {
                var queued = _operations.Dequeue();
                if (ReferenceEquals(queued, operation))
                {
                    found = true;
                }
                else
                {
                    _operations.Enqueue(queued);
                }
            }

            return found;
        }
    }

    private void ThrowIfDisposed()
    {
#if NET7_0_OR_GREATER
        ObjectDisposedException.ThrowIf(_disposed, this);
#else
        if (_disposed)
        {
            throw new ObjectDisposedException(GetType().FullName);
        }
#endif
    }

    private ObjectDisposedException Stopped() =>
        new(nameof(OrderBookModel), "The thread of the order book model has stopped.");

    /// <summary>
    /// Runs the work of the model and the operations of the other threads until the queue is closed.
    /// </summary>
    private void Drive()
    {
        try
        {
            var delay = 0;
            while (true)
            {
                bool closed;
                try
                {
                    // A poll ends when the work of the model has run, on a wake-up and on the close.
                    closed = _queue.Poll(-1, 0) == null;
                    delay = 0;
                }
                catch (Exception e)
                {
                    WriteError("Exception in the thread of an order book model", e);

                    // A failing poll may never see the close of the queue: a disposed model stops at once.
                    closed = _disposed;
                    if (!closed)
                    {
                        // Do not spin on an error that repeats.
                        delay = Math.Min(Math.Max(delay * 2, MinPollErrorDelay), MaxPollErrorDelay);
                        Thread.Sleep(delay);
                    }
                }

                RunOperations();
                if (closed)
                {
                    break;
                }
            }
        }
        finally
        {
            Operation[] rest;
            lock (_operations)
            {
                _stopped = true;
                rest = _operations.ToArray();
                _operations.Clear();
            }

            foreach (var operation in rest)
            {
                operation.Fail(Stopped());
            }

            if (_cleanupOnDriver)
            {
                Cleanup();
            }
        }
    }

    private void RunOperations()
    {
        while (true)
        {
            Operation operation;
            lock (_operations)
            {
                if (_operations.Count == 0)
                {
                    return;
                }

                operation = _operations.Dequeue();
            }

            operation.Run();
        }
    }

    /// <summary>
    /// Releases the native objects once the thread of the model has stopped.
    /// </summary>
    private void Cleanup()
    {
        TryCall(() => _model.RemoveListener(_listener));
        _listener.Dispose();
        _model.Dispose();
        _executor.Dispose();
        _queue.Dispose();
    }

    /// <summary>
    /// Raises <see cref="ModelChanged"/>; the native listener calls it on the thread of the model.
    /// </summary>
    private void OnModelChanged()
    {
        if (_disposed)
        {
            return;
        }

        EventHandler? handlers;
        lock (_syncRoot)
        {
            handlers = _modelChanged;
        }

        if (handlers == null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            if (_disposed)
            {
                return;
            }

            try
            {
                ((EventHandler)handler)(this, EventArgs.Empty);
            }
            catch (Exception e)
            {
                WriteError("Exception in a handler of OrderBookModel.ModelChanged", e);
            }
        }
    }

    /// <summary>
    /// A call that another thread passed to the thread of the model.
    /// </summary>
    private sealed class Operation
    {
        private readonly Action _action;
        private ExceptionDispatchInfo? _error;
        private bool _done;

        public Operation(Action action) =>
            _action = action;

        public void Run()
        {
            try
            {
                _action();
            }
            catch (Exception e)
            {
                _error = ExceptionDispatchInfo.Capture(e);
            }

            Complete();
        }

        public void Fail(Exception e)
        {
            _error = ExceptionDispatchInfo.Capture(e);
            Complete();
        }

        public void WaitAndRethrow()
        {
            lock (this)
            {
                while (!_done)
                {
                    Monitor.Wait(this);
                }
            }

            _error?.Throw();
        }

        private void Complete()
        {
            lock (this)
            {
                _done = true;
                Monitor.PulseAll(this);
            }
        }
    }
}
