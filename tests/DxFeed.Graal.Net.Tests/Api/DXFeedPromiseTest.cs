// <copyright file="DXEndpointLastEventsTest.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Executors;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class DXFeedPromiseTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // A race repeats until it has seen both outcomes, at least MinRaceIterations and at most MaxRaceIterations times.
    private const int MinRaceIterations = 200;
    private const int MaxRaceIterations = 4000;

    [Test]
    public void TestLastEventTask()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var publisher = endpoint.GetPublisher();

        var lastEvent = feed.GetLastEventAsync<Quote>("A");
        publisher.PublishEvents(new Quote("A"));
        Assert.That(lastEvent.Result, Is.Not.EqualTo(null));
        Assert.That(lastEvent.Result.EventSymbol, Is.EqualTo("A"));

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            using var cancelSource = new CancellationTokenSource();
            cancelSource.Cancel();
            await feed.GetLastEventAsync<Quote>("A", cancelSource.Token);
        });

        Assert.ThrowsAsync<JavaException>(async () =>
        {
            await feed.GetLastEventAsync<Quote>(null!);
        });
    }

    [Test]
    public void TestTimeSeriesEventTask()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var publisher = endpoint.GetPublisher();

        var lastEvent = feed.GetTimeSeriesAsync<Candle>("A", 0, long.MaxValue);
        publisher.PublishEvents(new Candle(CandleSymbol.ValueOf("A")));
        Assert.That(lastEvent.Result, Is.Not.EqualTo(null));
        Assert.That(lastEvent.Result.First().EventSymbol, Is.EqualTo("A"));

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            using var cancelSource = new CancellationTokenSource();
            cancelSource.Cancel();
            await feed.GetTimeSeriesAsync<Candle>("A", 0, long.MaxValue, cancelSource.Token);
        });

        Assert.ThrowsAsync<JavaException>(async () =>
        {
            await feed.GetTimeSeriesAsync<Candle>(null!, 0, long.MaxValue);
        });
    }

    [Test]
    public async Task GetLastEventAsyncIsCancelledByTheTokenAtOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var cancelSource = new CancellationTokenSource();
        var task = endpoint.GetFeed().GetLastEventAsync<Quote>("NEVER", cancelSource.Token);

        cancelSource.Cancel();

        await AssertCancelled(task);
    }

    [Test]
    public async Task GetTimeSeriesAsyncIsCancelledByTheTokenAtOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var cancelSource = new CancellationTokenSource();
        var task = endpoint.GetFeed().GetTimeSeriesAsync<Candle>("NEVER", 0, long.MaxValue, cancelSource.Token);

        cancelSource.Cancel();

        await AssertCancelled(task);
    }

    [Test]
    public async Task GetLastEventAsyncWithAnUnpumpedInPlaceExecutorIsCancelledByTheToken()
    {
        var executor = InPlaceExecutor.Create();
        using var endpoint = DXEndpoint.NewBuilder().WithRole(LocalHub).WithExecutor(executor).Build();
        using var cancelSource = new CancellationTokenSource();
        var task = endpoint.GetFeed().GetLastEventAsync<Quote>("A", cancelSource.Token);
        endpoint.GetPublisher().PublishEvents(new Quote("A"));

        cancelSource.Cancel();

        await AssertCancelled(task);
        executor.ProcessAllPendingTasks(); // Runs the handler that releases the promise.
    }

    [Test]
    public async Task GetLastEventAsyncWithAnInPlaceExecutorCompletesWhenTheExecutorRuns()
    {
        var executor = InPlaceExecutor.Create();
        using var endpoint = DXEndpoint.NewBuilder().WithRole(LocalHub).WithExecutor(executor).Build();
        var task = endpoint.GetFeed().GetLastEventAsync<Quote>("A");
        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 1 });

        var deadline = DateTime.UtcNow + Timeout;
        while (!task.IsCompleted && DateTime.UtcNow < deadline)
        {
            executor.ProcessAllPendingTasks();
            Thread.Yield();
        }

        var quote = await WithTimeout(task);
        Assert.That((quote.EventSymbol, quote.BidPrice), Is.EqualTo(("A", 1.0)));
    }

    [Test]
    public async Task GetLastEventAsyncIsCancelledByTheTokenAfterTheEndpointIsClosed()
    {
        // As in the C++ API, the close of the endpoint does not complete the promise: only the token ends the task.
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var cancelSource = new CancellationTokenSource();
        var task = endpoint.GetFeed().GetLastEventAsync<Quote>("NEVER", cancelSource.Token);

        endpoint.Close();
        Assert.That(task.IsCompleted, Is.False);
        cancelSource.Cancel();

        await AssertCancelled(task);
    }

    [Test]
    public void GetTimeSeriesAsyncFailsWhenTheEndpointIsClosed()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var task = endpoint.GetFeed().GetTimeSeriesAsync<Candle>("NEVER", 0, long.MaxValue);

        endpoint.Close();

        Assert.ThrowsAsync<JavaException>(async () => await WithTimeout(task));
    }

    [Test]
    public async Task GetLastEventAsyncCompletesWithTheDataThatIsAlreadyThere()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var sub = feed.CreateSubscription(typeof(Quote));
        var received = new CountdownEvent(1);
        sub.AddEventListener(events => received.Signal(events.Count()));
        sub.AddSymbols("A");
        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 2 });
        Assert.That(received.Wait(Timeout), Is.True, "The subscription has not received the event");

        var quote = await WithTimeout(feed.GetLastEventAsync<Quote>("A"));

        Assert.That((quote.EventSymbol, quote.BidPrice), Is.EqualTo(("A", 2.0)));
    }

    [Test]
    public async Task GetLastEventAsyncCompletesOrIsCancelledWhenTheCancellationRacesWithThePublication()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var publisher = endpoint.GetPublisher();

        var (completed, cancelled) = await Race(
            async (i, token) =>
                Assert.That((await feed.GetLastEventAsync<Quote>($"R{i}", token)).EventSymbol, Is.EqualTo($"R{i}")),
            i => publisher.PublishEvents(new Quote($"R{i}")));

        Assert.That(
            (completed > 0, cancelled > 0),
            Is.EqualTo((true, true)),
            $"{completed} completed, {cancelled} cancelled");
    }

    [Test]
    public async Task GetLastEventsAsyncReturnsTheEventsInTheOrderOfTheSymbols()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var task = endpoint.GetFeed().GetLastEventsAsync<Quote>(new[] { "A", "B", "C" });
        endpoint.GetPublisher().PublishEvents(
            new Quote("C") { BidPrice = 3 },
            new Quote("A") { BidPrice = 1 },
            new Quote("B") { BidPrice = 2 });

        var quotes = await WithTimeout(task);

        Assert.That(quotes.Select(q => (q.EventSymbol, q.BidPrice)), Is.EqualTo(new[]
        {
            ("A", 1.0),
            ("B", 2.0),
            ("C", 3.0),
        }));
    }

    [Test]
    public async Task GetLastEventsAsyncReturnsAnEventPerOccurrenceOfASymbol()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var task = endpoint.GetFeed().GetLastEventsAsync<Quote>(new[] { "A", "A" });
        endpoint.GetPublisher().PublishEvents(new Quote("A") { BidPrice = 1 });

        var quotes = await WithTimeout(task);

        Assert.That(quotes.Select(q => (q.EventSymbol, q.BidPrice)), Is.EqualTo(new[] { ("A", 1.0), ("A", 1.0) }));
    }

    [Test]
    public void GetLastEventsAsyncWithoutSymbolsMakesNoRequest()
    {
        // With the StreamFeed role every request fails, so an empty list proves that no request was made.
        using var endpoint = DXEndpoint.Create(StreamFeed);

        var task = endpoint.GetFeed().GetLastEventsAsync<Quote>(Array.Empty<object>());

        Assert.That((task.Status, task.Result), Is.EqualTo((TaskStatus.RanToCompletion, new List<Quote>())));
    }

    [Test]
    public async Task GetLastEventsAsyncIsCancelledByTheTokenWhenASymbolIsNeverPublished()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var cancelSource = new CancellationTokenSource();
        var task = endpoint.GetFeed().GetLastEventsAsync<Quote>(new[] { "A", "NEVER", "C" }, cancelSource.Token);
        endpoint.GetPublisher().PublishEvents(new Quote("A"), new Quote("C"));

        cancelSource.Cancel();

        await AssertCancelled(task);
    }

    [Test]
    [NonParallelizable] // Swaps Console.Error.
    public void GetLastEventsAsyncFailsAsAWholeWhenItsPromisesFail()
    {
        // With the StreamFeed role the request succeeds, and every promise of the list fails: the handlers race with
        // each other and with the awaiting side that cancels the rest. A release error or a handler exception is
        // written to Console.Error. PromiseAwaiterTest checks the release and the cancellation with a fake.
        using var endpoint = DXEndpoint.Create(StreamFeed);
        var feed = endpoint.GetFeed();
        var originalError = Console.Error;
        var error = new StringWriter();
        Console.SetError(error);
        try
        {
            for (var i = 0; i < 200; ++i)
            {
                var task = feed.GetLastEventsAsync<Quote>(new[] { "A", "B", "C" });
                var e = Assert.ThrowsAsync<JavaException>(async () => await WithTimeout(task));
                Assert.That(
                    (e!.JavaClassName, e.Message.EndsWith("Invalid event type and/or role", StringComparison.Ordinal)),
                    Is.EqualTo(("java.lang.IllegalArgumentException", true)));
            }
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.That(error.ToString(), Is.Empty);
    }

    [Test]
    public void GetLastEventsAsyncTellsAFailedRequestFromFailedPromises()
    {
        // FeedNative throws at once when dxfg_v4_DXFeed_getLastEventsPromises fails, before any promise exists, and
        // returns a task when the promises fail.
        using var streamFeed = DXEndpoint.Create(StreamFeed);
        using var localHub = DXEndpoint.Create(LocalHub);
        Task<Quote[]>? task = null;

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() =>
                task = streamFeed.GetFeed().GetNative().GetLastEventsAsync<Quote>(new object[] { "A", "B" }, default));
            Assert.ThrowsAsync<JavaException>(async () => await WithTimeout(task!));
            var e = Assert.Throws<JavaException>(() =>
                localHub.GetFeed().GetNative().GetLastEventsAsync<Quote>(new object[] { "A", null! }, default));
            Assert.That(e!.JavaClassName, Is.EqualTo("java.lang.NullPointerException"));
        });
    }

    [Test]
    [NonParallelizable] // Swaps Console.Error.
    public async Task GetLastEventsAsyncCompletesOrIsCancelledWhenTheCancellationRacesWithThePublication()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var publisher = endpoint.GetPublisher();
        var originalError = Console.Error;
        var error = new StringWriter();
        Console.SetError(error);
        (int Completed, int Cancelled) outcomes;
        try
        {
            outcomes = await Race(
                async (i, token) =>
                {
                    var symbols = Symbols(i);
                    var quotes = await feed.GetLastEventsAsync<Quote>(symbols, token);
                    Assert.That(quotes.Select(q => q.EventSymbol), Is.EqualTo(symbols));
                },
                i => publisher.PublishEvents(Symbols(i).Select(s => new Quote(s))));
        }
        finally
        {
            Console.SetError(originalError);
        }

        Assert.That(
            (outcomes.Completed > 0, outcomes.Cancelled > 0, error.ToString()),
            Is.EqualTo((true, true, string.Empty)),
            $"{outcomes.Completed} completed, {outcomes.Cancelled} cancelled");

        static string[] Symbols(int i) =>
            new[] { $"R{i}A", $"R{i}B", $"R{i}C" };
    }

    [Test]
    public async Task GetIndexedEventsAsyncReturnsTheSnapshot()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var task = endpoint.GetFeed().GetIndexedEventsAsync<Order>("AAPL", OrderSource.NTV);
        endpoint.GetPublisher().PublishEvents(
            NewOrder("AAPL", 2, 20, EventFlags.SnapshotBegin),
            NewOrder("AAPL", 1, 10, 0),
            NewOrder("AAPL", 0, double.NaN, EventFlags.SnapshotEnd | EventFlags.RemoveEvent));

        var orders = await WithTimeout(task);

        Assert.That(orders.Select(o => (o.EventSymbol, o.Index & 0xFFFFFFFF, o.Size, o.EventFlags)), Is.EqualTo(new[]
        {
            ("AAPL", 1L, 10.0, 0),
            ("AAPL", 2L, 20.0, 0),
        }));
    }

    [Test]
    public async Task GetIndexedEventsAsyncIsCancelledByTheTokenAtOnce()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var cancelSource = new CancellationTokenSource();
        var task = endpoint.GetFeed().GetIndexedEventsAsync<Order>("NEVER", OrderSource.NTV, cancelSource.Token);

        cancelSource.Cancel();

        await AssertCancelled(task);
    }

    [Test]
    public void GetIndexedEventsAsyncFailsWhenTheRequestFails()
    {
        using var endpoint = DXEndpoint.Create(StreamFeed);

        Assert.ThrowsAsync<JavaException>(async () =>
            await WithTimeout(endpoint.GetFeed().GetIndexedEventsAsync<Order>("AAPL", OrderSource.NTV)));
    }

    [Test]
    public void BulkAndIndexedRequestsCheckTheirArgumentsAndTheToken()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        using var cancelSource = new CancellationTokenSource();
        cancelSource.Cancel();

        Assert.Multiple(() =>
        {
            Assert.ThrowsAsync<ArgumentNullException>(async () => await feed.GetLastEventsAsync<Quote>(null!));
            Assert.ThrowsAsync<ArgumentNullException>(async () =>
                await feed.GetIndexedEventsAsync<Order>("AAPL", null!));
            Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await feed.GetLastEventsAsync<Quote>(new[] { "A" }, cancelSource.Token));
            Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await feed.GetIndexedEventsAsync<Order>("AAPL", OrderSource.NTV, cancelSource.Token));
            Assert.ThrowsAsync<JavaException>(async () =>
                await feed.GetIndexedEventsAsync<Order>(null!, OrderSource.NTV));
        });
    }

    private static Order NewOrder(string symbol, long index, double size, int eventFlags) =>
        new(symbol)
        {
            Index = index,
            EventSource = OrderSource.NTV,
            Size = size,
            OrderSide = Side.Buy,
            EventFlags = eventFlags,
        };

    /// <summary>
    /// Makes a request, then releases its publication (on a thread pool thread) and the cancellation of its token (on
    /// this thread, after a spin that grows from 1 to 2^20 iterations) at the same time, until both outcomes were seen.
    /// </summary>
    private static async Task<(int Completed, int Cancelled)> Race(
        Func<int, CancellationToken, Task> request,
        Action<int> publish)
    {
        var completed = 0;
        var cancelled = 0;
        for (var i = 0; i < MaxRaceIterations && (i < MinRaceIterations || completed == 0 || cancelled == 0); ++i)
        {
            using var cancelSource = new CancellationTokenSource();
            var task = request(i, cancelSource.Token);
            using var start = new Barrier(2);
            var iteration = i;
            var publication = Task.Run(() =>
            {
                start.SignalAndWait();
                publish(iteration);
            });
            start.SignalAndWait();
            Thread.SpinWait(1 << (i % 21));
            cancelSource.Cancel();
            await WithTimeout(publication);
            try
            {
                await WithTimeout(task);
                ++completed;
            }
            catch (OperationCanceledException)
            {
                ++cancelled;
            }
        }

        TestContext.Out.WriteLine($"{completed} completed, {cancelled} cancelled");
        return (completed, cancelled);
    }

    private static async Task<T> WithTimeout<T>(Task<T> task)
    {
        await WithTimeout((Task)task).ConfigureAwait(false);
        return await task.ConfigureAwait(false);
    }

    private static async Task WithTimeout(Task task)
    {
        // The delay is cancelled once the task completes, so that no timer outlives the test.
        using var delayCancellation = new CancellationTokenSource();
        if (await Task.WhenAny(task, Task.Delay(Timeout, delayCancellation.Token)).ConfigureAwait(false) != task)
        {
            Assert.Fail("The task has not completed");
        }

        delayCancellation.Cancel();
        await task.ConfigureAwait(false);
    }

    private static async Task AssertCancelled(Task task)
    {
        try
        {
            await WithTimeout(task);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Assert.Fail("The task has not been cancelled");
    }
}
