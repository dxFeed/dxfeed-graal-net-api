// <copyright file="RuntimeStatisticsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Features;

namespace DxFeed.Graal.Net.Tests;

[TestFixture]
public class RuntimeStatisticsTest
{
    private static readonly string[] Names =
    {
        "heapUsedBytes", "heapCommittedBytes", "heapMaxBytes", "youngGcCount", "youngGcTimeMs", "fullGcCount",
        "fullGcTimeMs", "threadCount", "peakThreadCount", "processCpuTimeNs", "uptimeMs", "allocatedBytes",
        "edenUsedBytes", "survivorUsedBytes", "oldUsedBytes", "daemonThreadCount", "totalStartedThreadCount",
        "availableProcessors",
    };

    [Test]
    public void TheStatisticsOfTheDefaultPackageAreGivenAndGrow()
    {
        var first = RuntimeStatistics.Get();
        Thread.Sleep(100);
        var second = RuntimeStatistics.Get();

        Assert.Multiple(() =>
        {
            Assert.That(second.HeapUsedBytes, Is.GreaterThan(0));
            Assert.That(second.HeapCommittedBytes, Is.GreaterThan(0));
            Assert.That(second.HeapMaxBytes, Is.GreaterThan(0));
            Assert.That(second.YoungGcCount, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.YoungGcTimeMs, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.FullGcCount, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.FullGcTimeMs, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.EdenUsedBytes, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.SurvivorUsedBytes, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.OldUsedBytes, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.AllocatedBytes, Is.GreaterThanOrEqualTo(-1));
            Assert.That(second.ThreadCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(second.PeakThreadCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(second.DaemonThreadCount, Is.GreaterThanOrEqualTo(0));
            Assert.That(second.TotalStartedThreadCount, Is.GreaterThanOrEqualTo(1));
            Assert.That(second.AvailableProcessors, Is.GreaterThanOrEqualTo(1));
            Assert.That(second.UptimeMs - first.UptimeMs, Is.GreaterThanOrEqualTo(50));
            Assert.That(second.ProcessCpuTimeNs, Is.GreaterThanOrEqualTo(first.ProcessCpuTimeNs));
            Assert.That(second.YoungGcCount, Is.GreaterThanOrEqualTo(first.YoungGcCount));
            Assert.That(second.FullGcCount, Is.GreaterThanOrEqualTo(first.FullGcCount));
        });
    }

    [Test]
    public void AnOldLibraryGivesNotSupportedBeforeTheNativeCall()
    {
        var e = Assert.Throws<NotSupportedException>(() => RuntimeStatistics.Get(new FeatureNative(_ => false)));
        Assert.That(e!.Message, Does.Contain(FeatureNative.RuntimeStatistics).And.Contain("3.17.0"));
    }

    [Test]
    public void TheNativeStructHasTheSizeOfTheCStruct() =>
        Assert.That(Marshal.SizeOf<RuntimeStatisticsNative>(), Is.EqualTo(18 * sizeof(long)));

    [Test]
    public void TheValuesMapInTheOrderOfTheCStruct()
    {
        var values = Enumerable.Range(1, 18).Select(i => (long)i).ToArray();
        var stats = RuntimeStatistics.FromNative(FromValues(values));

        Assert.That(
            new[]
            {
                stats.HeapUsedBytes, stats.HeapCommittedBytes, stats.HeapMaxBytes, stats.YoungGcCount,
                stats.YoungGcTimeMs, stats.FullGcCount, stats.FullGcTimeMs, stats.ThreadCount, stats.PeakThreadCount,
                stats.ProcessCpuTimeNs, stats.UptimeMs, stats.AllocatedBytes, stats.EdenUsedBytes,
                stats.SurvivorUsedBytes, stats.OldUsedBytes, stats.DaemonThreadCount, stats.TotalStartedThreadCount,
                stats.AvailableProcessors,
            },
            Is.EqualTo(values));
    }

    [Test]
    public void ToStringHasEveryValueAndKeepsMinusOne()
    {
        var values = Enumerable.Range(1, 18).Select(i => (long)i).ToArray();
        values[3] = -1;
        var text = RuntimeStatistics.FromNative(FromValues(values)).ToString();

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.StartWith("RuntimeStatistics{heapUsedBytes = 1, ").And.EndWith("}"));
            Assert.That(text, Does.Contain("youngGcCount = -1"));
            Assert.That(text, Does.Not.Contain("\n"));
            for (var i = 0; i < Names.Length; ++i)
            {
                Assert.That(text, Does.Contain($"{Names[i]} = {values[i]}"));
            }
        });
    }

    [Test]
    public void TheStatisticsAreGivenAfterTheEndpointsAreClosed()
    {
        var endpoint = DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.LocalHub).Build();
        endpoint.Close();
        DXEndpoint.NewBuilder().WithRole(DXEndpoint.Role.LocalHub).Build().CloseAndAwaitTermination();

        Assert.That(RuntimeStatistics.Get().UptimeMs, Is.GreaterThan(0));
    }

    [Test]
    public void TheStatisticsCanBeReadFromManyThreads()
    {
        var tasks = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() =>
            {
                for (var i = 0; i < 10; ++i)
                {
                    Assert.That(RuntimeStatistics.Get().HeapUsedBytes, Is.GreaterThan(0));
                }
            }))
            .ToArray();

        Assert.That(Task.WaitAll(tasks, TimeSpan.FromSeconds(60)), Is.True);
    }

    // Reads the struct from memory laid out as the C struct, as the native call fills it.
    private static RuntimeStatisticsNative FromValues(long[] values)
    {
        var ptr = Marshal.AllocHGlobal(values.Length * sizeof(long));
        try
        {
            Marshal.Copy(values, 0, ptr, values.Length);
            return Marshal.PtrToStructure<RuntimeStatisticsNative>(ptr);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }
}
