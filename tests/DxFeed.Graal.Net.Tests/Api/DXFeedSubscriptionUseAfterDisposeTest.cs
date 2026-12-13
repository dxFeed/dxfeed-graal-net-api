// <copyright file="DXFeedSubscriptionUseAfterDisposeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// The members of <see cref="DXFeedSubscription"/> that change or read its symbols, aggregation period and batch limit
/// after <see cref="DXFeedSubscription.Dispose"/> and <see cref="DXFeedSubscription.Close"/>, and during a concurrent
/// <see cref="DXFeedSubscription.Dispose"/>.
/// </summary>
[TestFixture]
public class DXFeedSubscriptionUseAfterDisposeTest
{
    private static readonly object[] Members =
    {
        new TestCaseData(new Action<DXFeedSubscription>(s => s.AddSymbols("A"))).SetName("AddSymbols(params)"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.AddSymbols(new List<object> { "A" })))
            .SetName("AddSymbols(IEnumerable)"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.RemoveSymbols("A"))).SetName("RemoveSymbols(params)"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.RemoveSymbols(new List<object> { "A" })))
            .SetName("RemoveSymbols(IEnumerable)"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.GetSymbols())).SetName("GetSymbols"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.SetSymbols("A"))).SetName("SetSymbols(params)"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.SetSymbols(new List<object> { "A" })))
            .SetName("SetSymbols(IEnumerable)"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.GetAggregationPeriod())).SetName("GetAggregationPeriod"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.SetAggregationPeriod(TimeSpan.FromSeconds(1))))
            .SetName("SetAggregationPeriod"),
        new TestCaseData(new Action<DXFeedSubscription>(s => _ = s.AggregationPeriod)).SetName("AggregationPeriod"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.Clear())).SetName("Clear"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.GetEventsBatchLimit())).SetName("GetEventsBatchLimit"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.SetEventsBatchLimit(10))).SetName("SetEventsBatchLimit"),
        new TestCaseData(new Action<DXFeedSubscription>(s => _ = s.EventsBatchLimit)).SetName("EventsBatchLimit"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.GetTotalDroppedEvents())).SetName("GetTotalDroppedEvents"),
        new TestCaseData(new Action<DXFeedSubscription>(s => _ = s.TotalDroppedEvents)).SetName("TotalDroppedEvents"),
        new TestCaseData(new Action<DXFeedSubscription>(s => s.GetAggregationPeriodInfo()))
            .SetName("GetAggregationPeriodInfo"),
    };

    [TestCaseSource(nameof(Members))]
    public void MemberThrowsObjectDisposedExceptionAfterDispose(Action<DXFeedSubscription> member)
    {
        var sub = new DXFeedSubscription(typeof(Quote));
        sub.Dispose();

        Assert.Throws<ObjectDisposedException>(() => member(sub));
    }

    [TestCaseSource(nameof(Members))]
    public void MemberOfAFeedSubscriptionThrowsObjectDisposedExceptionAfterDispose(Action<DXFeedSubscription> member)
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        var sub = endpoint.GetFeed().CreateSubscription(typeof(Quote));
        sub.AddSymbols("A");
        sub.Dispose();

        Assert.Throws<ObjectDisposedException>(() => member(sub));
    }

    [TestCaseSource(nameof(Members))]
    public void MemberIsAllowedAfterClose(Action<DXFeedSubscription> member)
    {
        using var sub = new DXFeedSubscription(typeof(Quote));

        // The native subscription has no aggregation period until one is set, and then its getter throws.
        sub.SetAggregationPeriod(TimeSpan.FromSeconds(1));
        sub.Close();

        Assert.DoesNotThrow(() => member(sub));
    }

    [Test]
    public void ClosedSubscriptionKeepsItsStateAsBefore()
    {
        using var sub = new DXFeedSubscription(typeof(Quote));
        sub.SetAggregationPeriod(TimeSpan.FromSeconds(1));
        sub.SetEventsBatchLimit(10);
        sub.AddSymbols("A");
        sub.Close();

        sub.AddSymbols("B");
        Assert.Multiple(() =>
        {
            Assert.That(sub.GetSymbols(), Is.EquivalentTo(new object[] { "A", "B" }));
            Assert.That(sub.GetEventsBatchLimit(), Is.EqualTo(10));
            Assert.That(sub.GetAggregationPeriod(), Is.EqualTo(TimeSpan.FromSeconds(1)));
        });
    }

    [Test]
    public void DisposeRacingNativeCallsThrowsOnlyObjectDisposedException()
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        var feed = endpoint.GetFeed();
        for (var round = 0; round < 200; ++round)
        {
            var sub = feed.CreateSubscription(typeof(Quote));
            using var start = new Barrier(3);
            var errors = new List<Exception>();

            // GetSymbols is not raced with SetSymbols: that pair crashes the native layer even without Dispose.
            var callers = new[]
            {
                new Thread(() => Call(sub, start, errors, s => s.SetSymbols("A", "B"))),
                new Thread(() => Call(sub, start, errors, s => s.GetEventsBatchLimit())),
            };
            foreach (var caller in callers)
            {
                caller.Start();
            }

            start.SignalAndWait();
            sub.Dispose();
            foreach (var caller in callers)
            {
                caller.Join();
            }

            Assert.That(errors, Is.Empty, $"Round {round}");
        }
    }

    private static void Call(
        DXFeedSubscription sub,
        Barrier start,
        List<Exception> errors,
        Action<DXFeedSubscription> call)
    {
        start.SignalAndWait();
        try
        {
            for (var i = 0; i < 50; ++i)
            {
                call(sub);
            }
        }
        catch (ObjectDisposedException)
        {
            // The subscription has been disposed: the expected end of the calls.
        }
        catch (Exception e)
        {
            lock (errors)
            {
                errors.Add(e);
            }
        }
    }
}
