// <copyright file="GracefulShutdown.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// The shutdown of the native library, which cannot be undone, so it runs in this child process. An endpoint connects
/// to an address where nothing listens; its state change listener calls <see cref="SdkShutdown.Shutdown()"/> and
/// prints the exception (<c>callFromListener</c>), then stays in the call until it is released. A thread polls an event
/// queue without a timeout. The main thread shuts the library down with a short timeout while the listener is in the
/// call, which the shutdown waits for (<c>heldShutdownInTime</c>), releases the listener and shuts the library down
/// again with a long timeout, which waits for the first one. It prints <c>shutdownInTime</c>, <c>isShutdown</c>
/// (before and after),
/// <c>endpointState</c>, <c>closedNotifications</c> (the listener calls for the closing of the endpoint, which the
/// shutdown closes after it has stopped the listeners),
/// <c>pollEnded</c> and <c>pollResult</c>, <c>pendingRequest</c> and <c>laterRequest</c> (the exceptions of the requests
/// made before and after the shutdown), <c>pendingHistoryRequest</c> and <c>laterHistoryRequest</c> (the same for the
/// requests of a <see cref="HistoryEndpoint"/> to a service that does not answer), <c>secondCallMs</c>, <c>pollAfterShutdown</c> of a queue created afterwards
/// and <c>closeAll</c>. The exit code is 0 when everything is as expected, 7 otherwise.
/// </summary>
internal static class GracefulShutdown
{
    /// <summary>
    /// The first argument of the command line that selects this scenario.
    /// </summary>
    public const string Option = "--graceful-shutdown";

    private const int Unexpected = 7;

    /// <summary>
    /// The limit of the second call, which has nothing to close and returns at once.
    /// </summary>
    private const long SecondCallLimitMs = 5000;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Runs the scenario.
    /// </summary>
    /// <returns>The exit code: 0 when the shutdown behaved as expected, 7 when it did not.</returns>
    public static int Run()
    {
        var shutdownStarted = 0;
        var closedNotifications = 0;
        string? callFromListener = null;
        using var listenerCalled = new ManualResetEventSlim();
        using var listenerReleased = new ManualResetEventSlim();
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.Feed);
        endpoint.AddStateChangeListener((_, newState) =>
        {
            if (newState == DXEndpoint.State.Closed)
            {
                Interlocked.Increment(ref closedNotifications);
                return;
            }

            if (Volatile.Read(ref shutdownStarted) != 0 || listenerCalled.IsSet)
            {
                return;
            }

            try
            {
                SdkShutdown.Shutdown();
                callFromListener = "returned";
            }
            catch (Exception e)
            {
                callFromListener = e.GetType().FullName;
            }

            listenerCalled.Set();
            listenerReleased.Wait(Timeout);
        });

        using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        using var queue = new EventQueue(subscription);
        IReadOnlyList<IEventType>? pollResult = Array.Empty<IEventType>();
        var poller = new Thread(() => pollResult = queue.Poll(System.Threading.Timeout.InfiniteTimeSpan, 0))
        {
            IsBackground = true,
        };
        poller.Start();

        var pendingRequest = endpoint.GetFeed().GetLastEventAsync<Quote>("PENDING");

        // The system accepts the connection, and nobody answers the request.
        var silentService = new TcpListener(IPAddress.Loopback, 0);
        silentService.Start();
        using var history = HistoryEndpoint.NewBuilder()
            .WithAddress($"http://127.0.0.1:{((IPEndPoint)silentService.LocalEndpoint).Port}/candledata")
            .Build();
        var pendingHistoryRequest = history.GetTimeSeriesAsync<Candle>("PENDING", 0, 1);
        endpoint.Connect("127.0.0.1:1");
        var listenerCalledInTime = listenerCalled.Wait(Timeout);
        var isShutdownBefore = SdkShutdown.IsShutdown;

        Volatile.Write(ref shutdownStarted, 1);
        var heldShutdownInTime = SdkShutdown.Shutdown(TimeSpan.FromSeconds(1));

        // The listener is still in the call: it could be waiting for the task.
        var pendingRequestResult = pendingRequest.IsCompleted ? Outcome(pendingRequest) : "pending";
        var pendingHistoryResult = pendingHistoryRequest.IsCompleted ? Outcome(pendingHistoryRequest) : "pending";
        listenerReleased.Set();
        var shutdownInTime = SdkShutdown.Shutdown(Timeout);
        var pollEnded = poller.Join(Timeout);

        using var laterEndpoint = DXEndpoint.Create(DXEndpoint.Role.Feed);
        var laterRequestResult = Outcome(laterEndpoint.GetFeed().GetLastEventAsync<Quote>("LATER"));
        var laterHistoryResult = Outcome(history.GetTimeSeriesAsync<Candle>("LATER", 0, 1));

        var stopwatch = Stopwatch.StartNew();
        SdkShutdown.Shutdown();
        var secondCallMs = stopwatch.ElapsedMilliseconds;

        using var laterSubscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        using var laterQueue = new EventQueue(laterSubscription);
        var pollAfterShutdown = laterQueue.Poll(TimeSpan.FromSeconds(5), 0) == null ? "null" : "events";

        SdkShutdown.CloseAllAndAwaitTermination();
        silentService.Stop();

        Console.WriteLine($"listenerCalled={listenerCalledInTime}");
        Console.WriteLine($"callFromListener={callFromListener}");
        Console.WriteLine($"isShutdownBefore={isShutdownBefore}");
        Console.WriteLine($"heldShutdownInTime={heldShutdownInTime}");
        Console.WriteLine($"shutdownInTime={shutdownInTime}");
        Console.WriteLine($"isShutdown={SdkShutdown.IsShutdown}");
        Console.WriteLine($"endpointState={endpoint.GetState()}");
        Console.WriteLine($"closedNotifications={Volatile.Read(ref closedNotifications)}");
        Console.WriteLine($"pollEnded={pollEnded}");
        Console.WriteLine($"pollResult={(pollResult == null ? "null" : "events")}");
        Console.WriteLine($"pendingRequest={pendingRequestResult}");
        Console.WriteLine($"laterRequest={laterRequestResult}");
        Console.WriteLine($"pendingHistoryRequest={pendingHistoryResult}");
        Console.WriteLine($"laterHistoryRequest={laterHistoryResult}");
        Console.WriteLine($"secondCallMs={secondCallMs}");
        Console.WriteLine($"pollAfterShutdown={pollAfterShutdown}");
        Console.WriteLine("closeAll=returned");

        var expected = listenerCalledInTime
                       && callFromListener == typeof(InvalidOperationException).FullName
                       && !isShutdownBefore
                       && !heldShutdownInTime
                       && shutdownInTime
                       && SdkShutdown.IsShutdown
                       && endpoint.GetState() == DXEndpoint.State.Closed
                       && Volatile.Read(ref closedNotifications) == 0
                       && pollEnded
                       && pollResult == null
                       && pendingRequestResult == nameof(JavaException)
                       && laterRequestResult == nameof(JavaException)
                       && pendingHistoryResult == nameof(JavaException)
                       && laterHistoryResult == nameof(JavaException)
                       && secondCallMs < SecondCallLimitMs
                       && pollAfterShutdown == "null";
        return expected ? 0 : Unexpected;
    }

    private static string Outcome(Task task)
    {
        try
        {
            return task.Wait(Timeout) ? "completed" : "pending";
        }
        catch (AggregateException e)
        {
            return e.InnerException!.GetType().Name;
        }
    }
}
