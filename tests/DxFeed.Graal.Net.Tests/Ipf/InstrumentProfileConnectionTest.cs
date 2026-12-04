// <copyright file="InstrumentProfileConnectionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Ipf.Live;

namespace DxFeed.Graal.Net.Tests.Ipf;

[TestFixture]
public class InstrumentProfileConnectionTest
{
    private static readonly string TestIpf = Path.Combine(TestContext.CurrentContext.TestDirectory, "ipf.txt");

    [Test]
    public void ConnectionKeepsItsAddressAndUpdatePeriod()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        connection.SetUpdatePeriod(12345);

        Assert.Multiple(() =>
        {
            Assert.That(connection.GetAddress(), Is.EqualTo(TestIpf));
            Assert.That(connection.GetUpdatePeriod(), Is.EqualTo(12345));
        });
        connection.Close();
    }

    [Test]
    public void ConnectionToAFileFillsTheCollectorAndNotifiesItsListener()
    {
        var collector = new InstrumentProfileCollector();
        var updated = new ConcurrentQueue<InstrumentProfile>();
        using var gotUpdate = new ManualResetEventSlim();
        InstrumentProfileUpdateListener listener = profiles =>
        {
            profiles.ForEach(updated.Enqueue);
            gotUpdate.Set();
        };
        collector.AddUpdateListener(listener);
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, collector);

        try
        {
            connection.Start();
            Assert.That(gotUpdate.Wait(TimeSpan.FromSeconds(30)), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(SpinWait.SpinUntil(() => connection.GetLastModified() != 0, TimeSpan.FromSeconds(10)),
                    Is.True);
                Assert.That(updated.Select(profile => profile.Symbol), Does.Contain("AAPL"));
                Assert.That(collector.View().Select(profile => profile.Symbol), Does.Contain("AAPL"));
                Assert.That(collector.GetLastUpdateTime(), Is.Positive);
            });
        }
        finally
        {
            collector.RemoveUpdateListener(listener);
            connection.Close();
        }
    }
}
