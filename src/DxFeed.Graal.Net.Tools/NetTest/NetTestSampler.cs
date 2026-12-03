// <copyright file="NetTestSampler.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Threading;
using DxFeed.Graal.Net.Api;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// Takes the sample of one statistics tick over the instances: their counters, one snapshot of the connectors and one
/// of the runtime. A failed connector snapshot keeps the previous connection count, so the watchdog never reads a
/// failure as "no connections", and a failed runtime read gives absent values, which print as <c>n/a</c>.
/// </summary>
public sealed class NetTestSampler
{
    private readonly IReadOnlyList<DXEndpoint> _endpoints;
    private readonly IReadOnlyList<NetTestInstanceCounters> _counters;
    private readonly Func<DXEndpoint, IReadOnlyList<MessageConnectorInfo>> _readConnectors;
    private readonly Func<RuntimeStatistics> _readRuntime;
    private int _connections;
    private int[] _instanceConnections;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestSampler"/> class.
    /// </summary>
    /// <param name="endpoints">The endpoints of the instances, in order.</param>
    /// <param name="counters">The counters of the instances, in the same order.</param>
    /// <param name="readConnectors">Reads the connectors of an endpoint.</param>
    /// <param name="readRuntime">Reads the runtime statistics.</param>
    public NetTestSampler(
        IReadOnlyList<DXEndpoint> endpoints,
        IReadOnlyList<NetTestInstanceCounters> counters,
        Func<DXEndpoint, IReadOnlyList<MessageConnectorInfo>> readConnectors,
        Func<RuntimeStatistics> readRuntime)
    {
        _endpoints = endpoints;
        _counters = counters;
        _readConnectors = readConnectors;
        _readRuntime = readRuntime;
        _instanceConnections = new int[endpoints.Count];
    }

    /// <summary>
    /// Gets the open connections of the last successful connector snapshot; the watchdog reads it from another
    /// thread.
    /// </summary>
    public int Connections =>
        Volatile.Read(ref _connections);

    /// <summary>
    /// Gets the runtime values of the statistics; a value that the isolate does not give (-1) is absent.
    /// </summary>
    /// <param name="statistics">The statistics.</param>
    /// <returns>The sample; the garbage collections are the young and the full ones together.</returns>
    public static NetTestRuntimeSample RuntimeSampleOf(RuntimeStatistics statistics)
    {
        static long? Value(long value) => value < 0 ? null : value;
        static long? Both(long one, long other) => one < 0 || other < 0 ? null : one + other;

        return new NetTestRuntimeSample(
            Value(statistics.HeapUsedBytes),
            Value(statistics.HeapCommittedBytes),
            Both(statistics.YoungGcCount, statistics.FullGcCount),
            Both(statistics.YoungGcTimeMs, statistics.FullGcTimeMs),
            Value(statistics.ProcessCpuTimeNs));
    }

    /// <summary>
    /// Takes the sample; the calls into the library come from the calling thread.
    /// </summary>
    /// <returns>The sample.</returns>
    public NetTestSample Take()
    {
        var connectors = new List<MessageConnectorInfo>();
        var perInstance = new int[_endpoints.Count];
        var total = 0;
        var failed = false;
        try
        {
            for (var i = 0; i < _endpoints.Count; i++)
            {
                foreach (var connector in _readConnectors(_endpoints[i]))
                {
                    connectors.Add(connector);
                    perInstance[i] += connector.ConnectionCount;
                }

                total += perInstance[i];
            }
        }
#pragma warning disable CA1031 // Any failure of the read is the same to the tool: the previous count stands.
        catch (Exception)
#pragma warning restore CA1031
        {
            failed = true;
        }

        if (failed)
        {
            total = Connections;
            perInstance = _instanceConnections;
        }
        else
        {
            Volatile.Write(ref _connections, total);
            _instanceConnections = perInstance;
        }

        NetTestRuntimeSample runtime;
        try
        {
            runtime = RuntimeSampleOf(_readRuntime());
        }
#pragma warning disable CA1031 // Likewise: absent values print as n/a.
        catch (Exception)
#pragma warning restore CA1031
        {
            runtime = default;
        }

        var instances = new NetTestInstanceTotals[_counters.Count];
        for (var i = 0; i < instances.Length; i++)
        {
            instances[i] = _counters[i].Totals();
        }

        return new NetTestSample
        {
            Instances = instances,
            Connections = total,
            InstanceConnections = perInstance,
            Connectors = failed ? null : connectors,
            Runtime = runtime,
        };
    }
}
