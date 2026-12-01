// <copyright file="DXEndpointLastEventsTest.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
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
    public async Task GetLastEventAsyncSurvivesACancellationThatRacesWithThePublication()
    {
        using var endpoint = DXEndpoint.Create(LocalHub);
        var feed = endpoint.GetFeed();
        var publisher = endpoint.GetPublisher();
        var completed = 0;
        var cancelled = 0;
        for (var i = 0; i < 200; ++i)
        {
            var symbol = $"R{i}";
            using var cancelSource = new CancellationTokenSource();
            var task = feed.GetLastEventAsync<Quote>(symbol, cancelSource.Token);
            var publication = Task.Run(() => publisher.PublishEvents(new Quote(symbol)));
            cancelSource.Cancel();
            await WithTimeout(publication);
            try
            {
                Assert.That((await WithTimeout(task)).EventSymbol, Is.EqualTo(symbol));
                ++completed;
            }
            catch (OperationCanceledException)
            {
                ++cancelled;
            }
        }

        Assert.That(completed + cancelled, Is.EqualTo(200));
    }

    private static async Task<T> WithTimeout<T>(Task<T> task)
    {
        if (await Task.WhenAny(task, Task.Delay(Timeout)).ConfigureAwait(false) != task)
        {
            Assert.Fail("The task has not completed");
        }

        return await task.ConfigureAwait(false);
    }

    private static async Task WithTimeout(Task task)
    {
        if (await Task.WhenAny(task, Task.Delay(Timeout)).ConfigureAwait(false) != task)
        {
            Assert.Fail("The task has not completed");
        }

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
