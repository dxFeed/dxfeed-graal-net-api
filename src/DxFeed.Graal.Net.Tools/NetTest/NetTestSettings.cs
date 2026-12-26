// <copyright file="NetTestSettings.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The settings and the small enums they use read better together.
#pragma warning disable SA1402

/// <summary>
/// The mode of a run: the first argument of the command line.
/// </summary>
public enum NetTestMode
{
    /// <summary>
    /// Publishes generated events (<c>p</c>).
    /// </summary>
    Producer,

    /// <summary>
    /// Receives events and reports the lag (<c>c</c>).
    /// </summary>
    Consumer,
}

/// <summary>
/// The event type that the instances publish or receive.
/// </summary>
public enum NetTestEventKind
{
    /// <summary>
    /// The Trade event.
    /// </summary>
    Trade,

    /// <summary>
    /// The TimeAndSale event.
    /// </summary>
    TimeAndSale,

    /// <summary>
    /// The Quote event.
    /// </summary>
    Quote,
}

/// <summary>
/// The contract of <c>-c</c>: what the consumer receives and, through it, the default roles of the endpoints.
/// </summary>
public enum NetTestCollector
{
    /// <summary>
    /// The stream contract.
    /// </summary>
    Stream,

    /// <summary>
    /// The ticker contract.
    /// </summary>
    Ticker,
}

/// <summary>
/// The role of the endpoints of a run.
/// </summary>
public enum NetTestRole
{
    /// <summary>
    /// <c>PUBLISHER</c>.
    /// </summary>
    Publisher,

    /// <summary>
    /// <c>STREAM_PUBLISHER</c>.
    /// </summary>
    StreamPublisher,

    /// <summary>
    /// <c>FEED</c>.
    /// </summary>
    Feed,

    /// <summary>
    /// <c>STREAM_FEED</c>.
    /// </summary>
    StreamFeed,
}

/// <summary>
/// How a consumer takes the events of its subscription.
/// </summary>
public enum NetTestDelivery
{
    /// <summary>
    /// From the calls of an event listener.
    /// </summary>
    Listener,

    /// <summary>
    /// From the polls of an event queue, on a thread of each instance.
    /// </summary>
    Poll,
}

/// <summary>
/// The parsed and validated command line of the NetTest tool.
/// </summary>
public sealed record NetTestSettings
{
    private const string NanoTimeProperty = "dxscheme.nanoTime";

    /// <summary>
    /// Gets the mode.
    /// </summary>
    public NetTestMode Mode { get; init; }

    /// <summary>
    /// Gets the address: <c>host:port</c> connects, <c>:port</c> listens.
    /// </summary>
    public string Address { get; init; } = string.Empty;

    /// <summary>
    /// Gets the number of symbols (the <c>total</c> of <c>-S</c>).
    /// </summary>
    public long Symbols { get; init; }

    /// <summary>
    /// Gets the IPF file of <c>-S total@file</c>, or null when the symbols are generated.
    /// </summary>
    public string? SymbolsFile { get; init; }

    /// <summary>
    /// Gets the number of instances.
    /// </summary>
    public int Instances { get; init; } = 1;

    /// <summary>
    /// Gets the total rate of all instances in events per second, or null when the generators run flat out.
    /// </summary>
    public long? RateLimit { get; init; }

    /// <summary>
    /// Gets the statistics period in milliseconds.
    /// </summary>
    public long PeriodMs { get; init; } = 10_000;

    /// <summary>
    /// Gets the name in the output lines.
    /// </summary>
    public string Name { get; init; } = "NetTest";

    /// <summary>
    /// Gets the number of events per publishing call.
    /// </summary>
    public int Batch { get; init; } = 100;

    /// <summary>
    /// Gets the event type.
    /// </summary>
    public NetTestEventKind Event { get; init; } = NetTestEventKind.Trade;

    /// <summary>
    /// Gets the contract of <c>-c</c>, or null without it.
    /// </summary>
    public NetTestCollector? Collector { get; init; }

    /// <summary>
    /// Gets the role of <c>--role</c>, or null when the mode and <c>-c</c> select it (see <see cref="Role"/>).
    /// </summary>
    public NetTestRole? ExplicitRole { get; init; }

    /// <summary>
    /// Gets a value indicating whether the publisher republishes the events of its pool.
    /// </summary>
    public bool Reuse { get; init; }

    /// <summary>
    /// Gets the way a consumer takes the events.
    /// </summary>
    public NetTestDelivery Delivery { get; init; } = NetTestDelivery.Listener;

    /// <summary>
    /// Gets a value indicating whether the publisher uses the deprecated publishing entry point.
    /// </summary>
    public bool Legacy { get; init; }

    /// <summary>
    /// Gets the duration of the run in milliseconds, or null when only a signal ends it.
    /// </summary>
    public long? DurationMs { get; init; }

    /// <summary>
    /// Gets the warm-up in milliseconds, or null without it.
    /// </summary>
    public long? WarmupMs { get; init; }

    /// <summary>
    /// Gets the path of the summary file, or null without it.
    /// </summary>
    public string? SummaryFile { get; init; }

    /// <summary>
    /// Gets the host of the metrics server; an IPv6 literal keeps its brackets.
    /// </summary>
    public string MetricsHost { get; init; } = "127.0.0.1";

    /// <summary>
    /// Gets the port of the metrics server (0 takes a free one), or null without the server.
    /// </summary>
    public int? MetricsPort { get; init; }

    /// <summary>
    /// Gets the arguments after the tool name as they were given.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the <c>-D</c> properties in the command-line order.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Properties { get; init; } =
        Array.Empty<KeyValuePair<string, string>>();

    /// <summary>
    /// Gets the <c>-Xmx</c>, <c>-Xms</c>, <c>-Xmn</c>, <c>-Xss</c> and <c>-XX:</c> tokens as given, in order.
    /// </summary>
    public IReadOnlyList<string> IsolateArguments { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the role of the endpoints: <c>--role</c> when given, else the role that <c>-c</c> selects for the mode.
    /// </summary>
    public NetTestRole Role
    {
        get
        {
            if (ExplicitRole is { } role)
            {
                return role;
            }

            return (Mode, Collector) switch
            {
                (NetTestMode.Producer, NetTestCollector.Stream) => NetTestRole.StreamPublisher,
                (NetTestMode.Producer, _) => NetTestRole.Publisher,
                (_, NetTestCollector.Ticker) => NetTestRole.Feed,
                _ => NetTestRole.StreamFeed,
            };
        }
    }

    /// <summary>
    /// Gets a value indicating whether the consumer receives conflated events: the role <c>FEED</c> with an event
    /// that has the ticker contract. Always false on a producer.
    /// </summary>
    public bool Conflated =>
        Mode == NetTestMode.Consumer && Role == NetTestRole.Feed && Event != NetTestEventKind.TimeAndSale;

    /// <summary>
    /// Gets the value of <c>dxscheme.nanoTime</c> for the endpoint builders: the last <c>-D</c> value, or
    /// <c>true</c>. Before SDK 3.21.0 the system property alone does not reach the endpoints of the stream roles.
    /// </summary>
    public string NanoTime
    {
        get
        {
            for (var i = Properties.Count - 1; i >= 0; i--)
            {
                if (Properties[i].Key == NanoTimeProperty)
                {
                    return Properties[i].Value;
                }
            }

            return "true";
        }
    }

    /// <summary>
    /// Gets a value indicating whether the endpoints carry the nanosecond part of the event time.
    /// </summary>
    public bool IsNanoTimeOn =>
        NanoTime.Equals("true", StringComparison.OrdinalIgnoreCase);
}
