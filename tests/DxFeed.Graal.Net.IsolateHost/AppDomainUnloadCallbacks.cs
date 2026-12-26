// <copyright file="AppDomainUnloadCallbacks.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NETFRAMEWORK
using System.Reflection;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
#endif

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// .NET Framework only: an application domain that uses the API is unloaded with nothing closed. It has endpoints that
/// reconnect every few milliseconds with state change, message connector and event listeners, a logging listener,
/// pending requests, and listeners that were removed and wait for the garbage collector of Java. A callback of
/// the native library into the unloaded domain fails the process with <c>AppDomainUnloadedException</c>, so the scenario
/// runs in this child process. After the unload the process lives on for a while and collects the garbage of the isolate
/// of that domain. A domain created before the unload must not notice it (<c>otherDomainReceives</c>), and a domain
/// created afterwards must be able to use the API. It prints <c>key=value</c> lines and exits with 0 when the process
/// survives. On other runtimes it prints <c>skipped=True</c> and exits with 0.
/// </summary>
internal static class AppDomainUnloadCallbacks
{
    /// <summary>
    /// The first argument of the command line that selects this scenario.
    /// </summary>
    public const string Option = "--appdomain-unload-callbacks";

    /// <summary>
    /// Runs the scenario.
    /// </summary>
    /// <returns>The exit code: 0 when the process survives.</returns>
    public static int Run()
    {
#if NETFRAMEWORK
        _ = CreateDomain("other", out var otherApi);
        Console.WriteLine($"otherDomainReceivesBefore={otherApi.ReceiveEvent()}");
        var first = CreateDomain("first", out var firstApi);
        Console.WriteLine($"callbacksBeforeUnload={firstApi.StartCallbacks()}");
        var isolate = firstApi.GetIsolate();
        AppDomain.Unload(first);
        Console.WriteLine("unloaded=True");

        // Time for the callbacks, then the finalizers: the native library checks the collected objects once a second.
        for (var i = 0; i < 3; ++i)
        {
            Thread.Sleep(TimeSpan.FromSeconds(1));
            CollectGarbage(isolate);
        }

        Thread.Sleep(TimeSpan.FromSeconds(2));
        Console.WriteLine("survived=True");
        Console.WriteLine($"otherDomainReceives={otherApi.ReceiveEvent()}");

        var second = CreateDomain("second", out var secondApi);
        Console.WriteLine($"newDomainReceives={secondApi.ReceiveEvent()}");
        Console.WriteLine($"callbacksOfNewDomain={secondApi.StartCallbacks()}");
        AppDomain.Unload(second);
        Console.WriteLine("secondUnloaded=True");
#else
        Console.WriteLine("skipped=True");
#endif
        return 0;
    }

#if NETFRAMEWORK
    private const string NativeLibraryName = "DxFeedGraalNativeSdk";

    private static AppDomain CreateDomain(string name, out Api api)
    {
        var domain = AppDomain.CreateDomain(name, null, AppDomain.CurrentDomain.SetupInformation);
        api = (Api)domain.CreateInstanceAndUnwrap(typeof(Api).Assembly.FullName, typeof(Api).FullName);
        return domain;
    }

    /// <summary>
    /// Collects the garbage of the isolate on a thread of its own: this one is attached to the isolate already, by the
    /// calls of the domain, and detaches when it exits, so it must not be detached here.
    /// </summary>
    /// <param name="isolate">The isolate.</param>
    private static void CollectGarbage(nint isolate)
    {
        var collected = false;
        var thread = new Thread(() =>
            collected = AttachThread(isolate, out var isolateThread) == 0 && Gc(isolateThread) >= 0 &&
                        DetachThread(isolateThread) == 0);
        thread.Start();
        thread.Join();
        if (!collected)
        {
            throw new InvalidOperationException("The garbage of the isolate was not collected");
        }
    }

    [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "graal_attach_thread")]
    private static extern int AttachThread(nint isolate, out nint thread);

    [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "graal_detach_thread")]
    private static extern int DetachThread(nint thread);

    [DllImport(NativeLibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "dxfg_v4_gc")]
    private static extern int Gc(nint thread);

    /// <summary>
    /// Uses the API in the domain it is created in.
    /// </summary>
    private sealed class Api : MarshalByRefObject
    {
        // The address of a closed local port and the shortest delay: the callbacks never stop.
        private const string Address = "127.0.0.1:1[reconnectDelay=1]";
        private const int EndpointCount = 10;
        private const int RemovedListenerCount = 100;
        private const int RequestCount = 100;

        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        // Static, so that nothing is finalized before the domain is unloaded.
        private static readonly List<object> Roots = new();

        private int _stateCalls;
        private int _connectorCalls;
        private int _logCalls;

        /// <summary>
        /// Leaves everything that calls back running.
        /// </summary>
        /// <returns><c>true</c> if every listener has been called.</returns>
        public bool StartCallbacks()
        {
            Logging.SetListener(_ => Interlocked.Increment(ref _logCalls));
            for (var i = 0; i < EndpointCount; ++i)
            {
                var endpoint = DXEndpoint.Create(DXEndpoint.Role.Feed);
                endpoint.AddStateChangeListener((_, _) => Interlocked.Increment(ref _stateCalls));
                endpoint.AddMessageConnectorListener(_ => Interlocked.Increment(ref _connectorCalls));
                var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
                subscription.AddEventListener(_ => { });
                subscription.AddSymbols("AAPL");
                Roots.Add(endpoint);
                Roots.Add(subscription);
            }

            var feed = ((DXEndpoint)Roots[0]).GetFeed();
            for (var i = 0; i < RequestCount; ++i)
            {
                Roots.Add(feed.GetLastEventAsync<Quote>("PENDING" + i));
                Roots.Add(feed.GetTimeSeriesAsync<Candle>(CandleSymbol.ValueOf($"PENDING{i}{{=d}}"), 0, long.MaxValue));
            }

            foreach (var endpoint in Roots.OfType<DXEndpoint>())
            {
                endpoint.Connect(Address);
            }

            var last = (DXEndpoint)Roots[0];
            for (var i = 0; i < RemovedListenerCount; ++i)
            {
                DXEndpoint.StateChangeListener removed = (_, _) => { };
                last.AddStateChangeListener(removed);
                last.RemoveStateChangeListener(removed);
            }

            return SpinWait.SpinUntil(
                () => Volatile.Read(ref _stateCalls) > 0 && Volatile.Read(ref _connectorCalls) > 0 &&
                      Volatile.Read(ref _logCalls) > 0,
                Timeout);
        }

        /// <summary>
        /// Publishes an event to a local hub and receives it.
        /// </summary>
        /// <returns><c>true</c> if the event is received.</returns>
        public bool ReceiveEvent()
        {
            using var received = new ManualResetEventSlim();
            using var hub = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
            using var subscription = hub.GetFeed().CreateSubscription(typeof(Quote));
            subscription.AddEventListener(_ => received.Set());
            subscription.AddSymbols("AAPL");
            hub.GetPublisher().PublishEvents(new Quote("AAPL") { BidPrice = 1 });
            return received.Wait(Timeout);
        }

        /// <summary>
        /// Gets the isolate of the domain, which the API does not expose.
        /// </summary>
        /// <returns>The pointer to the isolate.</returns>
        public nint GetIsolate()
        {
            _ = SdkVersion.Get();
            var type = typeof(SdkVersion).Assembly.GetType("DxFeed.Graal.Net.Native.Graal.Isolate", true)!;
            var instance = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)!.GetValue(null);
            return (nint)type.GetField("_isolateHandle", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(instance)!;
        }
    }
#endif
}
