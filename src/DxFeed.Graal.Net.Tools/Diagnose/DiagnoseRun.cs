// <copyright file="DiagnoseRun.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Api.Osub;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tools.Diagnose;

/// <summary>
/// The output of the Diagnose tool: each line is masked, printed and kept for the report file. The listeners of the
/// endpoint print from the threads of the library, so the lines are serialized.
/// </summary>
public sealed class DiagnosePrinter
{
    private readonly object _lock = new();
    private readonly StringBuilder _report = new();
    private readonly DiagnoseSecrets _secrets;
    private readonly TextWriter _output;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiagnosePrinter"/> class.
    /// </summary>
    /// <param name="secrets">The credentials to hide.</param>
    /// <param name="output">The output.</param>
    public DiagnosePrinter(DiagnoseSecrets secrets, TextWriter output)
    {
        _secrets = secrets;
        _output = output;
    }

    /// <summary>
    /// Gets the text of the report: all the lines printed so far.
    /// </summary>
    public string Report
    {
        get
        {
            lock (_lock)
            {
                return _report.ToString();
            }
        }
    }

    /// <summary>
    /// Masks and prints a line and keeps it for the report.
    /// </summary>
    /// <param name="text">The line.</param>
    public void Line(string text)
    {
        var safe = _secrets.Mask(text);
        lock (_lock)
        {
            _output.WriteLine(safe);
            _output.Flush();
            _report.Append(safe).Append('\n');
        }
    }
}

/// <summary>
/// The result of the diagnosis of one address.
/// </summary>
public sealed class DiagnoseResult
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DiagnoseResult"/> class.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="verdict">The verdict.</param>
    /// <param name="eventsPerType">The number of events of each type.</param>
    /// <param name="received">The pairs (event type, symbol) that received events.</param>
    /// <param name="wasConnected">Whether the endpoint was connected.</param>
    public DiagnoseResult(
        string address,
        DiagnoseVerdict verdict,
        IReadOnlyDictionary<string, long> eventsPerType,
        ISet<(string Type, string Symbol)> received,
        bool wasConnected)
    {
        Address = address;
        Verdict = verdict;
        EventsPerType = eventsPerType;
        Received = received;
        WasConnected = wasConnected;
    }

    /// <summary>
    /// Gets the address.
    /// </summary>
    public string Address { get; }

    /// <summary>
    /// Gets the verdict.
    /// </summary>
    public DiagnoseVerdict Verdict { get; }

    /// <summary>
    /// Gets the number of events of each type.
    /// </summary>
    public IReadOnlyDictionary<string, long> EventsPerType { get; }

    /// <summary>
    /// Gets the pairs (event type, symbol) that received events.
    /// </summary>
    public ISet<(string Type, string Symbol)> Received { get; }

    /// <summary>
    /// Gets a value indicating whether the endpoint was connected during the run.
    /// </summary>
    public bool WasConnected { get; }
}

/// <summary>
/// The diagnosis of the addresses of one run: the network probe, the endpoint, the events and the verdict of each
/// address, and the comparison of two.
/// </summary>
public sealed class DiagnoseRun
{
    /// <summary>
    /// The time of the DNS lookup and of one TCP connect of the network probe.
    /// </summary>
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromMilliseconds(3000);

    // The number of the first events of a type that the report shows.
    private const int FirstEvents = 5;

    // The number of the pairs received from one address only that a comparison lists.
    private const int OnlyFromLimit = 20;

    private readonly DiagnosePrinter _printer;
    private readonly IReadOnlyList<Type> _types;
    private readonly IReadOnlyList<object> _symbols;
    private readonly IReadOnlyDictionary<string, string> _properties;
    private readonly TimeSpan _duration;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiagnoseRun"/> class.
    /// </summary>
    /// <param name="printer">The output.</param>
    /// <param name="types">The event types, sorted by name.</param>
    /// <param name="symbols">The symbols.</param>
    /// <param name="properties">The properties of the endpoints.</param>
    /// <param name="duration">The time to collect the events of one address.</param>
    public DiagnoseRun(
        DiagnosePrinter printer,
        IReadOnlyList<Type> types,
        IReadOnlyList<object> symbols,
        IReadOnlyDictionary<string, string> properties,
        TimeSpan duration)
    {
        _printer = printer;
        _types = types;
        _symbols = symbols;
        _properties = properties;
        _duration = duration;
    }

    /// <summary>
    /// Names an exception for the output without its message: the Java class of a Java exception, otherwise the type.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The name.</returns>
    public static string ExceptionName(Exception exception) =>
        exception is JavaException { JavaClassName: { } javaClass }
            ? javaClass
            : DiagnoseProbe.ErrorName(exception);

    /// <summary>
    /// Returns the name of a symbol for the verdict: <see cref="DiagnoseRunSummary.Wildcard"/> for the wildcard.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>The name.</returns>
    public static string SymbolName(object symbol) =>
        symbol is WildcardSymbol ? DiagnoseRunSummary.Wildcard : symbol.ToString() ?? string.Empty;

    /// <summary>
    /// Diagnoses one address: the probe, the endpoint, the events and the verdict.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The result.</returns>
    public DiagnoseResult Address(string address)
    {
        var p = _printer;
        p.Line(string.Empty);
        p.Line("=== Address: " + address);
        var (anyHost, anyResolved, anyTcpConnected) = Probe(address);

        var collector = new Collector();
        var wasConnected = 0;
        string? connectFailure = null;
        ConnectionError? lastError = null;

        p.Line("Endpoint:");
        using (var endpoint = DXEndpoint.NewBuilder()
                   .WithRole(DXEndpoint.Role.Feed)
                   .WithProperties(_properties)
                   .WithName("DiagnoseTool")
                   .Build())
        {
            endpoint.AddStateChangeListener((oldState, newState) =>
            {
                if (newState == DXEndpoint.State.Connected)
                {
                    Interlocked.Exchange(ref wasConnected, 1);
                }

                p.Line($"  {TimeText(Now())} {StateName(oldState)} -> {StateName(newState)}");
            });

            try
            {
                // The count of the errors of a connector grows with each new error.
                var lastCounts = new Dictionary<string, long>();
                endpoint.AddMessageConnectorListener(info =>
                {
                    if (info.LastError is not { } error)
                    {
                        return;
                    }

                    lock (lastCounts)
                    {
                        var key = info.Name + " " + info.Address;
                        if (lastCounts.TryGetValue(key, out var count) && error.Count <= count)
                        {
                            return;
                        }

                        lastCounts[key] = error.Count;
                    }

                    p.Line($"  {TimeText(Now())} connection error: {ErrorText(error)}");
                });
            }
            catch (Exception e)
            {
                p.Line("  the connection errors are not printed: " + ExceptionName(e));
            }

            var subscriptions = new List<DXFeedSubscription>();
            try
            {
                foreach (var type in _types)
                {
                    var subscription = endpoint.GetFeed().CreateSubscription(type);
                    var name = type.Name;
                    subscription.AddEventListener(events => collector.Collect(name, events));
                    subscription.AddSymbols(_symbols);
                    subscriptions.Add(subscription);
                }

                Interlocked.Exchange(ref collector.ConnectMillis, Now());
                try
                {
                    endpoint.Connect(address);
                    Thread.Sleep(_duration);
                }
                catch (Exception e)
                {
                    connectFailure = ExceptionName(e);
                    p.Line("  the address is not accepted: " + connectFailure);
                }

                try
                {
                    foreach (var connector in endpoint.GetConnectors())
                    {
                        p.Line("  connector: " + ConnectorText(connector));
                    }

                    lastError = endpoint.GetLastConnectionError();
                }
                catch (Exception e)
                {
                    p.Line("  the connectors are not available: " + ExceptionName(e));
                }

                try
                {
                    endpoint.CloseAndAwaitTermination();
                }
                catch (Exception e)
                {
                    p.Line("  close failed: " + ExceptionName(e));
                }
            }
            finally
            {
                foreach (var subscription in subscriptions)
                {
                    subscription.Dispose();
                }
            }
        }

        var typeNames = _types.Select(type => type.Name).ToList();
        PrintEvents(collector, typeNames);

        var summary = new DiagnoseRunSummary
        {
            Types = typeNames,
            Symbols = _symbols.Select(SymbolName).ToList(),
            WasConnected = Volatile.Read(ref wasConnected) != 0,
            LastErrorCategory = lastError?.Category,
            LastErrorText = lastError == null ? null : ErrorText(lastError),
            NoHostResolved = anyHost && !anyResolved,
        };
        Dictionary<string, long> eventsPerType;
        lock (collector)
        {
            foreach (var pair in collector.Symbols.Keys)
            {
                summary.Received.Add(pair);
            }

            eventsPerType = collector.Types.ToDictionary(pair => pair.Key, pair => pair.Value.Count);
        }

        var verdict = DiagnoseVerdict.Compute(summary);
        if (connectFailure != null && verdict.Kind == DiagnoseVerdictKind.CannotConnect)
        {
            verdict.Hint = "The endpoint did not accept the address: " + connectFailure;
        }

        p.Line("Verdict: " + DiagnoseVerdict.Name(verdict.Kind));
        if (verdict.Hint.Length > 0)
        {
            p.Line("Hint: " + verdict.Hint);
        }

        foreach (var missing in verdict.Missing)
        {
            p.Line("  no events: " + missing);
        }

        if (anyTcpConnected && !summary.WasConnected)
        {
            p.Line("Note: the TCP probe connected but the endpoint did not: often TLS, a login or a proxy.");
        }

        return new DiagnoseResult(address, verdict, eventsPerType, summary.Received, summary.WasConnected);
    }

    /// <summary>
    /// Prints the comparison of the results of two addresses.
    /// </summary>
    /// <param name="first">The result of the first address.</param>
    /// <param name="second">The result of the second address.</param>
    public void Comparison(DiagnoseResult first, DiagnoseResult second)
    {
        var p = _printer;
        p.Line(string.Empty);
        p.Line("=== Comparison");
        foreach (var result in new[] { first, second })
        {
            p.Line(Invariant(
                $"  {result.Address}: {DiagnoseVerdict.Name(result.Verdict.Kind)}, {result.EventsPerType.Values.Sum()} ") +
                Invariant($"events, {(result.WasConnected ? "connected" : "not connected")}"));
        }

        var types = new SortedSet<string>(
            first.EventsPerType.Keys.Concat(second.EventsPerType.Keys),
            StringComparer.Ordinal);
        foreach (var type in types)
        {
            p.Line(Invariant($"  {type}: {Count(first, type)} vs {Count(second, type)}"));
        }

        OnlyIn(first, second);
        OnlyIn(second, first);
        p.Line(first.Verdict.Kind == second.Verdict.Kind
            ? "  The verdicts are the same."
            : "  The verdicts differ.");

        static long Count(DiagnoseResult result, string type) =>
            result.EventsPerType.TryGetValue(type, out var count) ? count : 0;
    }

    private static long Now() =>
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private static string TimeText(long millis) =>
        TimeFormat.Default.WithMillis().Format(millis);

    private static string Invariant(FormattableString text) =>
        text.ToString(CultureInfo.InvariantCulture);

    // NotConnected -> NOT_CONNECTED, as the other APIs print the states.
    private static string StateName(DXEndpoint.State state)
    {
        var name = state.ToString();
        var text = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                text.Append('_');
            }

            text.Append(char.ToUpperInvariant(name[i]));
        }

        return text.ToString();
    }

    /// <summary>
    /// The text of a connection error without its message: <c>connect to &lt;address&gt; failed (&lt;category&gt;):
    /// &lt;exception class&gt;</c>, or <c>connection to ... dropped</c> for a dropped connection.
    /// </summary>
    private static string ErrorText(ConnectionError error)
    {
        var what = error.Dropped
            ? $"connection to {error.Address} dropped"
            : $"connect to {error.Address} failed";
        return error.ExceptionClassName is { } type
            ? $"{what} ({error.Category}): {type}"
            : $"{what} ({error.Category})";
    }

    /// <summary>
    /// The text of a connector: its name, address, kind and state, the addresses it is connected to, its connections
    /// and the bytes read and written. Its last error is printed by the listener, without the message.
    /// </summary>
    private static string ConnectorText(MessageConnectorInfo connector)
    {
        var text = new StringBuilder();
        text.Append(connector.Name).Append(' ').Append(connector.Address)
            .Append(", ").Append(connector.Kind).Append(", ").Append(connector.State);
        if (connector.CurrentAddresses.Count > 0)
        {
            text.Append(", connected to ").Append(string.Join(",", connector.CurrentAddresses));
        }

        text.Append(Invariant(
            $", {connector.ConnectionCount} connections ({connector.ClosedConnectionCount} closed), ") +
            Invariant($"read {connector.Statistics.ReadBytes} bytes, written {connector.Statistics.WrittenBytes} bytes"));
        return text.ToString();
    }

    /// <summary>
    /// The time of an event for the lag: its event time, else the time of a quote, a trade or a time-series event;
    /// 0 when it has none.
    /// </summary>
    private static long EventTime(IEventType e)
    {
        if (e.EventTime != 0)
        {
            return e.EventTime;
        }

        return e switch
        {
            Quote quote => quote.Time,
            TradeBase trade => trade.Time,
            ITimeSeriesEvent timeSeries => timeSeries.Time,
            _ => 0,
        };
    }

    private (bool AnyHost, bool AnyResolved, bool AnyTcpConnected) Probe(string address)
    {
        var p = _printer;
        bool anyHost = false, anyResolved = false, anyTcpConnected = false;
        p.Line(Invariant(
            $"Network probe (DNS, then a TCP connect to each IP address, {ProbeTimeout.TotalMilliseconds} ms each):"));
        foreach (var target in DiagnoseAddress.Split(address))
        {
            if (target.Skipped != null)
            {
                p.Line($"  {target.Part}: skipped, {target.Skipped}");
                continue;
            }

            anyHost = true;
            var name = Invariant($"{target.Host}:{target.Port}");
            var probe = DiagnoseProbe.Probe(target.Host, target.Port, ProbeTimeout);
            if (!probe.Resolved)
            {
                p.Line($"  {name}: DNS failed: {probe.Error}");
                continue;
            }

            anyResolved = true;
            p.Line(Invariant($"  {name}: resolved to {probe.Ips.Count} IP address(es)"));
            foreach (var ip in probe.Ips)
            {
                if (ip.Connected)
                {
                    anyTcpConnected = true;
                    p.Line(Invariant($"    {ip.Ip}: TCP connected in {ip.Millis} ms"));
                }
                else
                {
                    p.Line(Invariant($"    {ip.Ip}: TCP failed after {ip.Millis} ms: {ip.Error}"));
                }
            }
        }

        if (!anyHost)
        {
            p.Line("  (no host:port part to probe)");
        }

        return (anyHost, anyResolved, anyTcpConnected);
    }

    private void PrintEvents(Collector collector, IEnumerable<string> types)
    {
        var p = _printer;
        lock (collector)
        {
            p.Line("Events:");
            foreach (var type in types)
            {
                if (!collector.Types.TryGetValue(type, out var stats) || stats.Count == 0)
                {
                    p.Line($"  {type}: no events");
                    continue;
                }

                p.Line(Invariant(
                    $"  {type}: {stats.Count} events, the first one {stats.FirstAfterMillis ?? 0} ms after the connect"));
                foreach (var e in stats.First)
                {
                    p.Line("    " + e);
                }

                if (stats.SnapshotBegin + stats.SnapshotEnd + stats.TxPending + stats.RemoveEvent > 0)
                {
                    p.Line(Invariant(
                        $"    flags: SNAPSHOT_BEGIN {stats.SnapshotBegin}, SNAPSHOT_END {stats.SnapshotEnd}, ") +
                        Invariant($"TX_PENDING {stats.TxPending}, REMOVE_EVENT {stats.RemoveEvent}"));
                }

                p.Line(stats.LagCount > 0
                    ? Invariant(
                        $"    receive time - event time: min {stats.LagMin} ms, avg {stats.LagSum / stats.LagCount} ms, ") +
                        Invariant($"max {stats.LagMax} ms")
                    : "    receive time - event time: n/a (the events have no time)");
            }

            if (collector.Symbols.Count > 0)
            {
                p.Line("Last event per symbol:");
                foreach (var pair in collector.Symbols)
                {
                    p.Line(Invariant(
                        $"  {pair.Key.Type} {pair.Key.Symbol}: {TimeText(pair.Value.LastMillis)} ({pair.Value.Count} events)"));
                }
            }
        }
    }

    private void OnlyIn(DiagnoseResult has, DiagnoseResult lacks)
    {
        var count = 0;
        foreach (var pair in has.Received.OrderBy(pair => pair.Type, StringComparer.Ordinal)
                     .ThenBy(pair => pair.Symbol, StringComparer.Ordinal))
        {
            if (lacks.Received.Contains(pair))
            {
                continue;
            }

            if (++count <= OnlyFromLimit)
            {
                _printer.Line($"  only from {has.Address}: {pair.Type} {pair.Symbol}");
            }
        }

        if (count > OnlyFromLimit)
        {
            _printer.Line(Invariant($"  only from {has.Address}: {count - OnlyFromLimit} more"));
        }
    }

    /// <summary>
    /// The statistics of the events of one type.
    /// </summary>
    private sealed class TypeStats
    {
        public long Count { get; set; }

        public List<string> First { get; } = new();

        // The time from the connect to the first event, ms.
        public long? FirstAfterMillis { get; set; }

        public long SnapshotBegin { get; set; }

        public long SnapshotEnd { get; set; }

        public long TxPending { get; set; }

        public long RemoveEvent { get; set; }

        public long LagMin { get; set; } = long.MaxValue;

        public long LagMax { get; set; } = long.MinValue;

        public long LagSum { get; set; }

        public long LagCount { get; set; }
    }

    /// <summary>
    /// The last event of a type and symbol.
    /// </summary>
    private sealed class SymbolStats
    {
        public long Count { get; set; }

        public long LastMillis { get; set; }
    }

    /// <summary>
    /// What the event listeners collect; the listeners run on the threads of the library and lock the collector.
    /// </summary>
    private sealed class Collector
    {
        // Written before the connect, read by the listeners.
#pragma warning disable SA1401
        public long ConnectMillis;
#pragma warning restore SA1401

        public Dictionary<string, TypeStats> Types { get; } = new();

        public SortedDictionary<(string Type, string Symbol), SymbolStats> Symbols { get; } =
            new(Comparer<(string Type, string Symbol)>.Create((a, b) =>
            {
                var byType = string.CompareOrdinal(a.Type, b.Type);
                return byType != 0 ? byType : string.CompareOrdinal(a.Symbol, b.Symbol);
            }));

        public void Collect(string type, IEnumerable<IEventType> events)
        {
            var receiveMillis = Now();
            lock (this)
            {
                if (!Types.TryGetValue(type, out var stats))
                {
                    stats = new TypeStats();
                    Types[type] = stats;
                }

                foreach (var e in events)
                {
                    stats.FirstAfterMillis ??= receiveMillis - Interlocked.Read(ref ConnectMillis);
                    stats.Count++;
                    if (stats.First.Count < FirstEvents)
                    {
                        stats.First.Add(e.ToString() ?? string.Empty);
                    }

                    if (e is IIndexedEvent indexed)
                    {
                        var flags = indexed.EventFlags;
                        stats.SnapshotBegin += (flags & EventFlags.SnapshotBegin) != 0 ? 1 : 0;
                        stats.SnapshotEnd += (flags & EventFlags.SnapshotEnd) != 0 ? 1 : 0;
                        stats.TxPending += (flags & EventFlags.TxPending) != 0 ? 1 : 0;
                        stats.RemoveEvent += (flags & EventFlags.RemoveEvent) != 0 ? 1 : 0;
                    }

                    var time = EventTime(e);
                    if (time > 0)
                    {
                        var lag = receiveMillis - time;
                        stats.LagMin = Math.Min(stats.LagMin, lag);
                        stats.LagMax = Math.Max(stats.LagMax, lag);
                        stats.LagSum += lag;
                        stats.LagCount++;
                    }

                    var key = (type, e.EventSymbol ?? "?");
                    if (!Symbols.TryGetValue(key, out var symbol))
                    {
                        symbol = new SymbolStats();
                        Symbols[key] = symbol;
                    }

                    symbol.Count++;
                    symbol.LastMillis = receiveMillis;
                }
            }
        }
    }
}
