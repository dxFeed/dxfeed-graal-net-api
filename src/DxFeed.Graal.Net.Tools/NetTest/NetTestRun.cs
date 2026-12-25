// <copyright file="NetTestRun.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Ipf;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The hooks are the seams of the run and only the run reads them.
#pragma warning disable SA1402

/// <summary>
/// The seams of a run: what a test replaces and observes.
/// </summary>
public sealed class NetTestRunHooks
{
    /// <summary>
    /// Gets the timeouts of the starvation watchdog of the consumer.
    /// </summary>
    public NetTestWatchdogTimeouts Watchdog { get; init; } = NetTestWatchdogTimeouts.Default;

    /// <summary>
    /// Gets the read of the connectors of an endpoint.
    /// </summary>
    public Func<DXEndpoint, IReadOnlyList<MessageConnectorInfo>> ReadConnectors { get; init; } =
        endpoint => endpoint.GetConnectors();

    /// <summary>
    /// Gets the read of the runtime statistics.
    /// </summary>
    public Func<RuntimeStatistics> ReadRuntime { get; init; } = RuntimeStatistics.Get;

    /// <summary>
    /// Gets the hook called on the statistics thread with every sample.
    /// </summary>
    public Action<NetTestSample>? OnSample { get; init; }

    /// <summary>
    /// Gets the hook called on the producer once its server sockets are bound and before the first batch, with the
    /// endpoints; a test starts its consumer there, so that no batch is published before it subscribes.
    /// </summary>
    public Action<IReadOnlyList<DXEndpoint>>? BeforeGenerators { get; init; }

    /// <summary>
    /// Gets the description of the tool for the summary; read from the library when null.
    /// </summary>
    public NetTestToolInfo? Info { get; init; }
}

/// <summary>
/// A run of NetTest: one endpoint per instance, the generators or the receivers, one statistics thread and the end of
/// the run in the order of the specification. It touches no static state and no console: the output, the stop and the
/// clock come in as arguments, so that a test runs it in the process.
/// </summary>
// The stops are disposed at the end of the run unless a generator that did not stop may still touch them.
#pragma warning disable CA1001
public sealed class NetTestRun
{
    private const string ToolName = NetTestParser.ToolName;
    private const string NanoTimeProperty = "dxscheme.nanoTime";
    private const int ServerBindTimeoutMs = 3000;
    private const int GeneratorStopSeconds = 5;
    private const int WatchTickMs = 200;
    private const int PollLimit = 4096;
    private static readonly TimeSpan PollTimeout = TimeSpan.FromMilliseconds(100);

    private readonly NetTestSettings _s;
    private readonly NetTestStop _external;
    private readonly Output _output;
    private readonly INetTestClock _clock;
    private readonly NetTestRunHooks _hooks;

    // The stop of the generators, the receivers and the wait of the main thread; the reporter has its own so that its
    // last block follows the generators.
    private readonly NetTestStop _halt = new();
    private readonly NetTestStop _reportStop = new();
    private readonly List<DXEndpoint> _endpoints = new();
    private readonly List<DXFeedSubscription> _subscriptions = new();
    private readonly List<EventQueue> _queues = new();
    private readonly List<Thread> _pollers = new();
    private readonly List<Thread> _threads = new();
    private readonly object _failureLock = new();
    private NetTestStatus _failureStatus = NetTestStatus.Ok;
    private string? _failure;
    private bool _stuck;
    private NetTestMetricsServer? _metrics;
    private NetTestToolInfo? _info;
    private NetTestPublishCounters? _publish;
    private NetTestLagInterval? _runLags;

    private NetTestRun(
        NetTestSettings settings,
        NetTestStop stop,
        Output output,
        INetTestClock clock,
        NetTestRunHooks hooks)
    {
        _s = settings;
        _external = stop;
        _output = output;
        _clock = clock;
        _hooks = hooks;
    }

    /// <summary>
    /// Runs the tool for the settings and writes the summary file when asked to.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="stop">The stop that a signal handler requests; the run ends like after the duration.</param>
    /// <param name="stdout">The standard output.</param>
    /// <param name="stderr">The standard error.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="hooks">The seams of the run; null for the defaults.</param>
    /// <returns>The exit code: 0, or 1 for a failure of the run.</returns>
    public static int Execute(
        NetTestSettings settings,
        NetTestStop stop,
        TextWriter stdout,
        TextWriter stderr,
        INetTestClock clock,
        NetTestRunHooks? hooks = null)
    {
        // Every message of the run passes the mask: an exception of the library may quote the address.
        var output = new Output(stdout, stderr, NetTestSecrets.Of(settings));
        var run = new NetTestRun(settings, stop, output, clock, hooks ?? new NetTestRunHooks());
        try
        {
            var result = run.Run();
            if (result.Error != null)
            {
                output.Error($"{ToolName}: {result.Error}");
            }

            if (settings.SummaryFile is { } file)
            {
                var failure = NetTestSummary.Write(file, NetTestSummary.Format(settings, run.GetInfo(), result));
                if (failure != null)
                {
                    output.Error($"{ToolName}: cannot write the summary file '{file}': {failure}");
                    return 1;
                }
            }

            return result.Status.ExitCode();
        }
        finally
        {
            // After the summary: a scrape during the end of the run still gets the last text.
            run._metrics?.Dispose();
        }
    }

    private static DXEndpoint.Role ToRole(NetTestRole role) =>
        role switch
        {
            NetTestRole.Publisher => DXEndpoint.Role.Publisher,
            NetTestRole.StreamPublisher => DXEndpoint.Role.StreamPublisher,
            NetTestRole.Feed => DXEndpoint.Role.Feed,
            _ => DXEndpoint.Role.StreamFeed,
        };

    /// <summary>
    /// Tells whether the address has a tape: <c>tape:</c> at its start, or after a bracket or a comma of a multiple one.
    /// </summary>
    private static bool HasTape(string address)
    {
        for (var at = address.IndexOf("tape:", StringComparison.Ordinal); at >= 0;
             at = address.IndexOf("tape:", at + 1, StringComparison.Ordinal))
        {
            if (at == 0 || address[at - 1] is '(' or ',')
            {
                return true;
            }
        }

        return false;
    }

    private static Type ToType(NetTestEventKind kind) =>
        kind switch
        {
            NetTestEventKind.TimeAndSale => typeof(TimeAndSale),
            NetTestEventKind.Quote => typeof(Quote),
            _ => typeof(Trade),
        };

    private NetTestRunResult Run()
    {
        var start = _clock.UtcNanos();
        NetTestRunResult result;
        try
        {
            result = RunCore(start);
        }
#pragma warning disable CA1031 // The tool reports any failure of the library as the error of the run, with its summary.
        catch (Exception e)
#pragma warning restore CA1031
        {
            result = new NetTestRunResult
            {
                Status = NetTestStatus.Error,
                Error = e.Message,
                Report = new NetTestRunReport { StartEpochNanos = start, EndEpochNanos = _clock.UtcNanos() },
            };
        }
        finally
        {
            StopThreads();
            CloseEndpoints();
            if (!_stuck)
            {
                _halt.Dispose();
                _reportStop.Dispose();
            }
        }

        return result;
    }

    private NetTestRunResult RunCore(long start)
    {
        if (_s.MetricsPort is { } metricsPort && StartMetrics(metricsPort) is { } metricsError)
        {
            return Ended(NetTestStatus.Error, metricsError, start);
        }

        try
        {
            foreach (var property in _s.Properties)
            {
                SystemProperty.SetProperty(property.Key, property.Value);
            }
        }
#pragma warning disable CA1031 // See Run.
        catch (Exception e)
#pragma warning restore CA1031
        {
            return Ended(NetTestStatus.Error, $"cannot set the system property: {e.Message}", start);
        }

        var symbols = ReadSymbols(out var symbolsError);
        if (symbols == null)
        {
            return symbolsError == null
                ? Ended(NetTestStatus.StoppedBySignal, null, start)
                : Ended(NetTestStatus.Error, symbolsError, start);
        }

        return _s.Mode == NetTestMode.Producer
            ? RunProducer(symbols, start)
            : RunConsumer(symbols, start);
    }

    private NetTestToolInfo GetInfo() =>
        _info ??= _hooks.Info ?? NetTestToolInfo.Read();

    /// <summary>
    /// Binds the metrics port, before the symbols and before any endpoint, prints the metrics line and serves the empty
    /// exposition until the first sample.
    /// </summary>
    /// <param name="port">The port.</param>
    /// <returns>Null when the server runs, else the reason.</returns>
    private string? StartMetrics(int port)
    {
        if (!NetTestMetricsServer.TryStart(_s.Name, _s.MetricsHost, port, out var server, out var error))
        {
            return error;
        }

        _metrics = server;
        _runLags = _s.Mode == NetTestMode.Consumer ? new NetTestLagInterval() : null;
        _output.Out(NetTestLines.MetricsLine(_s.Name, server!.Host, server.Port) + Environment.NewLine);
        server.Update(NetTestExposition.Render(MetricsInput(null, null)));
        return null;
    }

    /// <summary>
    /// The hook of the statistics thread: renders the exposition of the sample. The server thread only serves the
    /// cached text, so it never calls the library.
    /// </summary>
    private void PublishMetrics(NetTestSample sample, NetTestIntervalTaken taken)
    {
        if (taken.Lags is { } lags)
        {
            _runLags?.Add(lags);
        }

        _metrics?.Update(NetTestExposition.Render(MetricsInput(sample, taken)));
    }

    private NetTestMetricsInput MetricsInput(NetTestSample? sample, NetTestIntervalTaken? taken)
    {
        var records = new long[_s.Instances];
        var connections = new int[_s.Instances];
        if (sample != null)
        {
            for (var i = 0; i < records.Length; i++)
            {
                records[i] = i < sample.Instances.Count ? sample.Instances[i].Records : 0;
                connections[i] = i < sample.InstanceConnections.Count ? sample.InstanceConnections[i] : 0;
            }
        }

        var info = GetInfo();
        return new NetTestMetricsInput
        {
            Side = _s.Mode,
            Name = _s.Name,
            Version = NetTestSummary.ToolVersion(),
            SdkVersion = info.SdkVersion,
            Role = NetTestSummary.RoleName(_s.Role),
            Event = _s.Event.ToString(),
            Collector = _s.Collector?.ToString().ToLowerInvariant(),
            InstanceRecords = records,
            InstanceConnections = connections,
            Lags = _runLags,
            PublishNanos = taken?.PublishNanosTotal ?? 0,
            PublishCalls = _publish?.Calls ?? 0,
            ScheduleSlipNanos = taken?.SlipEndNanos,
            Connectors = sample?.Connectors is { } connectors ? NetTestConnectorTotals.Of(connectors) : null,
            Runtime = sample?.Runtime ?? default,
        };
    }

    private NetTestRunResult Ended(NetTestStatus status, string? error, long start) =>
        new()
        {
            Status = status,
            Error = error,
            Report = new NetTestRunReport { StartEpochNanos = start, EndEpochNanos = _clock.UtcNanos() },
        };

    /// <summary>
    /// Builds the symbols on a worker, so that a stop ends the run while a large set is still being built.
    /// </summary>
    /// <param name="error">The error, or null with a null result when the stop came first.</param>
    /// <returns>The symbols, or null.</returns>
    private IReadOnlyList<string>? ReadSymbols(out string? error)
    {
        error = null;
        IReadOnlyList<string>? symbols = null;
        string? failure = null;
        string? warning = null;
        using var done = new ManualResetEventSlim(false);
        var worker = new Thread(() =>
        {
            try
            {
                if (_s.SymbolsFile is { } file)
                {
                    symbols = ReadFile(file, out failure, out warning);
                }
                else
                {
                    symbols = NetTestSymbols.Generate((int)_s.Symbols);
                }
            }
#pragma warning disable CA1031 // A thread must not end the process: the failure is the error of the run.
            catch (Exception e)
#pragma warning restore CA1031
            {
                failure = e.Message;
            }
            finally
            {
                try
                {
                    done.Set();
                }
                catch (ObjectDisposedException)
                {
                    // The run ended without waiting.
                }
            }
        })
        {
            IsBackground = true,
            Name = "NetTest symbols",
        };
        worker.Start();
        if (WaitHandle.WaitAny(new[] { _external.WaitHandle, done.WaitHandle }) == 0 && !done.IsSet)
        {
            // The worker is left to finish in the background.
            return null;
        }

        if (failure != null)
        {
            error = failure;
            return null;
        }

        if (warning != null)
        {
            _output.Error($"{ToolName}: warning: {warning}");
        }

        return symbols;
    }

    private List<string>? ReadFile(string file, out string? failure, out string? warning)
    {
        failure = null;
        warning = null;
        var profiles = new InstrumentProfileReader().ReadFromFile(file);
        var symbols = new List<string>();
        foreach (var profile in profiles)
        {
            if (symbols.Count >= _s.Symbols)
            {
                break;
            }

            if (!string.IsNullOrEmpty(profile.Symbol))
            {
                symbols.Add(profile.Symbol);
            }
        }

        if (symbols.Count == 0)
        {
            failure = $"the symbol file '{file}' has no symbols";
            return null;
        }

        if (symbols.Count < _s.Symbols)
        {
            warning = $"the symbol file '{file}' has {symbols.Count} symbols, fewer than the {_s.Symbols} asked for";
        }

        return symbols;
    }

    private DXEndpoint BuildEndpoint(int instance)
    {
        var role = _s.Role;
        var builder = DXEndpoint.NewBuilder()
            .WithRole(ToRole(role))
            .WithName($"{_s.Name}.{instance}")
            .WithProperty(NanoTimeProperty, _s.NanoTime);
        if (role is NetTestRole.StreamPublisher or NetTestRole.StreamFeed)
        {
            // Before SDK 3.21.0 these endpoints do not read the system properties: the builder gets what it supports.
            foreach (var property in _s.Properties)
            {
                if (property.Key != "name" && builder.SupportsProperty(property.Key))
                {
                    builder.WithProperty(property.Key, property.Value);
                }
            }
        }

        var endpoint = builder.Build();
        _endpoints.Add(endpoint);
        return endpoint;
    }

    private void Fail(NetTestStatus status, string message)
    {
        lock (_failureLock)
        {
            if (_failure == null)
            {
                _failureStatus = status;
                _failure = message;
            }
        }

        try
        {
            _halt.Request();
        }
        catch (ObjectDisposedException)
        {
            // The run has ended already.
        }
    }

    private Thread StartThread(string name, Action body)
    {
        var thread = new Thread(() =>
        {
            try
            {
                body();
            }
#pragma warning disable CA1031 // A thread must not end the process: the failure is the error of the run.
            catch (Exception e)
#pragma warning restore CA1031
            {
                Fail(NetTestStatus.Error, e.Message);
            }
        })
        {
            IsBackground = true,
            Name = name,
        };
        _threads.Add(thread);
        thread.Start();
        return thread;
    }

    /// <summary>
    /// Stops and joins the threads that are still running before the endpoints close under them. On the regular end
    /// they have ended already; after a failure part-way through the run (an address the endpoint rejects) the
    /// statistics thread and the generators started before it are still running.
    /// </summary>
    private void StopThreads()
    {
        // A generator stuck in a publishing call is left behind on purpose.
        if (_stuck || _threads.TrueForAll(thread => !thread.IsAlive))
        {
            return;
        }

        _halt.Request();
        _reportStop.Request();

        // The close of the subscriptions ends the polls at once, so the pollers do not wait for their timeouts.
        CloseSubscriptions();
        var deadline = _clock.MonotonicNanos() + (GeneratorStopSeconds * 1_000_000_000L);
        foreach (var thread in _threads)
        {
            var left = Math.Max(0, (deadline - _clock.MonotonicNanos()) / 1_000_000);
            if (!thread.Join((int)left))
            {
                _stuck = true;
            }
        }
    }

    /// <summary>
    /// Waits until the server sockets of the endpoints are bound; null when they are, else the error.
    /// </summary>
    private string? AwaitServerSockets()
    {
        var deadline = _clock.MonotonicNanos() + (ServerBindTimeoutMs * 1_000_000L);
        MessageConnectorInfo? pending = null;
        while (true)
        {
            pending = null;
            foreach (var endpoint in _endpoints)
            {
                pending = _hooks.ReadConnectors(endpoint).FirstOrDefault(c =>
                    c.Kind == MessageConnectorKind.ServerSocket && c.State != MessageConnectorState.Connected);
                if (pending != null)
                {
                    break;
                }
            }

            if (pending == null || _external.IsRequested)
            {
                return null;
            }

            if (_clock.MonotonicNanos() >= deadline)
            {
                return $"the server socket '{pending.Address}' ({pending.Name}) did not start in " +
                       $"{ServerBindTimeoutMs} ms (is the port already in use?)";
            }

            _external.Wait(TimeSpan.FromMilliseconds(5));
        }
    }

    private bool WaitMain(long? durationMs, Func<string?>? check, out bool durationEnded)
    {
        durationEnded = false;
        var deadline = durationMs is { } ms ? _clock.MonotonicNanos() + (ms * 1_000_000L) : (long?)null;
        var handles = new[] { _external.WaitHandle, _halt.WaitHandle };
        while (true)
        {
            var step = WatchTickMs;
            if (deadline is { } end)
            {
                var left = (end - _clock.MonotonicNanos() + 999_999) / 1_000_000;
                if (left <= 0)
                {
                    durationEnded = true;
                    return true;
                }

                step = (int)Math.Min(step, left);
            }

            if (WaitHandle.WaitAny(handles, step) != WaitHandle.WaitTimeout)
            {
                return true;
            }

            if (check?.Invoke() is { } message)
            {
                Fail(NetTestStatus.NoData, message);
                return true;
            }
        }
    }

    private NetTestRunResult RunProducer(IReadOnlyList<string> symbols, long start)
    {
        if (_s.Role == NetTestRole.Publisher && HasTape(_s.Address))
        {
            _output.Error(
                $"{ToolName}: warning: the tape of the role PUBLISHER drops the oldest records when it falls behind " +
                "the publisher; --role STREAM_PUBLISHER (or -c stream) slows the publisher down instead");
        }

        var counters = new List<NetTestInstanceCounters>();
        var publish = new NetTestPublishCounters();
        _publish = publish;
        var publishers = new List<DXPublisher>();
        for (var i = 1; i <= _s.Instances; i++)
        {
            var endpoint = BuildEndpoint(i);
            endpoint.Connect(_s.Address);
            publishers.Add(endpoint.GetPublisher());
            counters.Add(new NetTestInstanceCounters());
        }

        if (AwaitServerSockets() is { } bindError)
        {
            return Ended(NetTestStatus.Error, bindError, start);
        }

        _hooks.BeforeGenerators?.Invoke(_endpoints);
        var limiter = _s.RateLimit is { } rate ? new NetTestLimiter(rate, _s.Batch, _halt, _clock) : null;
        var sampler = new NetTestSampler(_endpoints, counters, _hooks.ReadConnectors, _hooks.ReadRuntime);
        var reporter = NewReporter(
            sampler,
            () => new NetTestIntervalTaken
            {
                WarmupStartEpochNanos = publish.FirstBatchEpochNanos,
                PublishNanosTotal = publish.Nanos,
                SlipMaxNanos = limiter != null ? publish.TakeIntervalSlipMax() : null,
                SlipEndNanos = limiter != null ? publish.SlipLastNanos : null,
            });
        NetTestReporterOutcome? outcome = null;
        var statistics = StartThread("NetTest statistics", () => outcome = reporter.Run());

        var generators = new List<Thread>();
        for (var i = 1; i <= _s.Instances; i++)
        {
            var pool = new NetTestEventPool(_s.Event, symbols, i);
            var publisher = publishers[i - 1];
            var generator = new NetTestGenerator(
                pool,
                _s.Batch,
                _s.Reuse,
                limiter,
                _halt,
                counters[i - 1],
                publish,
                _clock,
                _s.Legacy ? batch => publisher.PublishEventsLegacy(batch) : batch => publisher.PublishEvents(batch));
            generators.Add(StartThread($"NetTest generator {i}", generator.Run));
        }

        WaitMain(_s.DurationMs, null, out var durationEnded);
        _halt.Request();

        // The generators stop between their calls; one that does not in time is left behind.
        var deadline = _clock.MonotonicNanos() + (GeneratorStopSeconds * 1_000_000_000L);
        foreach (var generator in generators)
        {
            var left = Math.Max(0, (deadline - _clock.MonotonicNanos()) / 1_000_000);
            if (!generator.Join((int)left))
            {
                _stuck = true;
            }
        }

        if (_stuck)
        {
            _output.Error(
                $"{ToolName}: warning: a generator did not stop in {GeneratorStopSeconds} s (is the publishing " +
                "call blocked?); the endpoints are closed without waiting for it");
        }

        _reportStop.Request();
        statistics.Join();
        var end = _clock.UtcNanos();
        if (!_stuck)
        {
            foreach (var endpoint in _endpoints)
            {
                try
                {
                    endpoint.AwaitProcessed();
                }
#pragma warning disable CA1031 // See Run.
                catch (Exception e)
#pragma warning restore CA1031
                {
                    Fail(NetTestStatus.Error, $"cannot wait until the publisher has processed its records: {e.Message}");
                    break;
                }
            }
        }

        var connectors = ReadConnectorsOnce();
        var events = counters.Sum(c => c.Records);
        return Finish(
            start,
            end,
            durationEnded,
            outcome,
            connectors,
            publishSummary: new NetTestPublishSummary(publish.Calls, events, publish.Nanos),
            slipLast: limiter != null ? publish.SlipLastNanos : null,
            shared: null);
    }

    private NetTestRunResult RunConsumer(IReadOnlyList<string> symbols, long start)
    {
        var kind = _s.Event;
        var shared = new NetTestConsumerShared(_halt, _s.IsNanoTimeOn);
        var counters = new List<NetTestInstanceCounters>();
        for (var i = 1; i <= _s.Instances; i++)
        {
            var slice = NetTestSymbols.Slice(symbols, i, _s.Instances);
            var instanceCounters = new NetTestInstanceCounters();
            counters.Add(instanceCounters);
            var receiver = new NetTestReceiver(shared, instanceCounters, kind, slice, _clock);
            var endpoint = BuildEndpoint(i);
            var subscription = endpoint.GetFeed().CreateSubscription(ToType(kind));
            _subscriptions.Add(subscription);

            // The listener or the queue comes before the symbols, so that the first events are not missed.
            if (_s.Delivery == NetTestDelivery.Poll)
            {
                var queue = new EventQueue(subscription);
                _queues.Add(queue);
                var name = $"{_s.Name}.{i}";
                _pollers.Add(StartThread($"{name} poll", () => Poll(queue, receiver, name)));
            }
            else
            {
                subscription.AddEventListener(receiver.OnEvents);
            }

            subscription.AddSymbols(slice.Cast<object>());
        }

        var sampler = new NetTestSampler(_endpoints, counters, _hooks.ReadConnectors, _hooks.ReadRuntime);
        var reporter = NewReporter(
            sampler,
            () => new NetTestIntervalTaken
            {
                WarmupStartEpochNanos = shared.FirstRecordEpochNanos,
                Lags = shared.TakeLags(),
            });
        NetTestReporterOutcome? outcome = null;
        var statistics = StartThread("NetTest statistics", () => outcome = reporter.Run());

        // The endpoints connect last, when the subscriptions are in place.
        foreach (var endpoint in _endpoints)
        {
            endpoint.Connect(_s.Address);
        }

        var watchdog = new NetTestWatchdog(_hooks.Watchdog);
        WaitMain(
            _s.DurationMs,
            () => watchdog.Check(_clock.MonotonicNanos(), sampler.Connections, shared.LastRecordMonotonicNanos),
            out var durationEnded);
        _halt.Request();

        // The pollers end before the last block: the close of a subscription returns its poll at once.
        CloseSubscriptions();
        JoinPollers();
        _reportStop.Request();
        statistics.Join();
        var end = _clock.UtcNanos();
        var connectors = ReadConnectorsOnce();
        if (shared.NanoMissing)
        {
            Fail(
                NetTestStatus.NanoMissing,
                $"the first {NetTestConsumerShared.NanoCheckEvents} events have the nanosecond part 0: a hop of the " +
                "path lacks dxscheme.nanoTime=true (run with -Ddxscheme.nanoTime=false to receive without it)");
        }

        return Finish(start, end, durationEnded, outcome, connectors, null, null, shared);
    }

    /// <summary>
    /// The loop of the poller of an instance: polls the queue until it closes or the run is halted. A call that
    /// returns events counts as a call of the listener; a failed poll stops the run.
    /// </summary>
    private void Poll(EventQueue queue, NetTestReceiver receiver, string name)
    {
        try
        {
            while (!_halt.IsRequested)
            {
                var events = queue.Poll(PollTimeout, PollLimit);
                if (events == null)
                {
                    return;
                }

                if (events.Count > 0)
                {
                    receiver.OnEvents(events);
                }
            }
        }
#pragma warning disable CA1031 // A failed poll is the error of the run; nothing may escape the thread.
        catch (Exception e)
#pragma warning restore CA1031
        {
            // A poll that fails after the halt is a part of the close.
            if (!_halt.IsRequested)
            {
                Fail(NetTestStatus.Error, $"cannot poll the event queue of the endpoint {name}: {e.Message}");
            }
        }
    }

    private void JoinPollers()
    {
        foreach (var poller in _pollers)
        {
            // A poll returns within its timeout at the latest.
            if (!poller.Join(GeneratorStopSeconds * 1000))
            {
                _stuck = true;
            }
        }
    }

    private void CloseSubscriptions()
    {
        foreach (var subscription in _subscriptions)
        {
            try
            {
                subscription.Close();
            }
#pragma warning disable CA1031 // The end of the run closes what it can.
            catch (Exception)
#pragma warning restore CA1031
            {
                // Closed already, or the isolate is gone.
            }
        }
    }

    private NetTestReporter NewReporter(NetTestSampler sampler, Func<NetTestIntervalTaken> take) =>
        new(
            _s.Mode,
            _s.Name,
            _s.PeriodMs,
            _s.WarmupMs,
            _clock,
            _reportStop,
            sampler.Take,
            take,
            _output.Out)
        {
            OnSample = _hooks.OnSample,
            OnInterval = _metrics != null ? PublishMetrics : null,
        };

    private List<MessageConnectorInfo> ReadConnectorsOnce()
    {
        var connectors = new List<MessageConnectorInfo>();
        foreach (var endpoint in _endpoints)
        {
            try
            {
                connectors.AddRange(_hooks.ReadConnectors(endpoint));
            }
#pragma warning disable CA1031 // The summary of a run keeps what could be read.
            catch (Exception)
#pragma warning restore CA1031
            {
                // The connectors of this endpoint are left out.
            }
        }

        return connectors;
    }

    private NetTestRunResult Finish(
        long start,
        long end,
        bool durationEnded,
        NetTestReporterOutcome? outcome,
        IReadOnlyList<MessageConnectorInfo> connectors,
        NetTestPublishSummary? publishSummary,
        long? slipLast,
        NetTestConsumerShared? shared)
    {
        NetTestStatus status;
        string? error;
        lock (_failureLock)
        {
            status = _failureStatus;
            error = _failure;
        }

        if (error == null)
        {
            status = durationEnded || !_external.IsRequested ? NetTestStatus.Ok : NetTestStatus.StoppedBySignal;
        }
        else if (status is NetTestStatus.NoData or NetTestStatus.NanoMissing)
        {
            error = $"{status.Name()}: {error}";
        }

        var report = new NetTestRunReport
        {
            StartEpochNanos = start,
            EndEpochNanos = end,
            Intervals = outcome?.Intervals ?? new List<NetTestIntervalRecord>(),
            E2e = shared != null ? outcome?.E2e ?? new NetTestLagInterval() : null,
            SymbolsSeen = shared?.SymbolsSeen,
            Publish = publishSummary,
            SlipLastNanos = slipLast,
            FirstRuntime = outcome?.FirstRuntime,
            LastRuntime = outcome?.LastRuntime,
            Connectors = connectors,
        };
        return new NetTestRunResult { Status = status, Error = error, Report = report };
    }

    private void CloseEndpoints()
    {
        // The subscriptions close first, which closes their queues and ends the polls; the queues are disposed before
        // the endpoints close, as an open queue that holds events no poll took holds the close of an endpoint back.
        CloseSubscriptions();
        foreach (var queue in _queues)
        {
            try
            {
                queue.Dispose();
            }
#pragma warning disable CA1031 // See above.
            catch (Exception)
#pragma warning restore CA1031
            {
                // Disposed already, or the isolate is gone.
            }
        }

        foreach (var endpoint in _endpoints)
        {
            try
            {
                if (_stuck)
                {
                    endpoint.Close();
                }
                else
                {
                    endpoint.CloseAndAwaitTermination();
                }
            }
#pragma warning disable CA1031 // See above.
            catch (Exception)
#pragma warning restore CA1031
            {
                // Closed already, or the isolate is gone.
            }
        }

        _queues.Clear();
        _pollers.Clear();
        _subscriptions.Clear();
        _endpoints.Clear();
    }

    /// <summary>
    /// The output of the run: one lock for both writers, so that a block of lines and a warning never mix. A message on
    /// stderr has the credentials masked; the statistics lines on stdout hold only numbers and the name.
    /// </summary>
    private sealed class Output
    {
        private readonly object _lock = new();
        private readonly TextWriter _stdout;
        private readonly TextWriter _stderr;
        private readonly NetTestSecrets _secrets;

        public Output(TextWriter stdout, TextWriter stderr, NetTestSecrets secrets)
        {
            _stdout = stdout;
            _stderr = stderr;
            _secrets = secrets;
        }

        public void Out(string text)
        {
            lock (_lock)
            {
                _stdout.Write(text);
                _stdout.Flush();
            }
        }

        public void Error(string line)
        {
            lock (_lock)
            {
                _stderr.Write(_secrets.Mask(line) + Environment.NewLine);
                _stderr.Flush();
            }
        }
    }
}
