// <copyright file="DXFeedSubscriptionConcurrentSymbolsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// <see cref="DXFeedSubscription.GetSymbols"/> on one thread while another thread changes the symbols of the same
/// subscription. Before the fix, these tests crash the test host.
/// </summary>
[TestFixture]
public class DXFeedSubscriptionConcurrentSymbolsTest
{
    private const int Rounds = 200;
    private const int CallsPerRound = 50;

    [Test]
    public void GetSymbolsDuringSetSymbolsReturnsOneOfTheSets()
    {
        var ab = new HashSet<object> { "A", "B" };
        var cd = new HashSet<object> { "C", "D" };
        var results = Race(
            (sub, i) => sub.SetSymbols(i % 2 == 0 ? new object[] { "A", "B" } : new object[] { "C", "D" }));

        Assert.That(
            results.Where(r => r.Count != 0 && !r.SetEquals(ab) && !r.SetEquals(cd)),
            Is.Empty);
    }

    [Test]
    public void GetSymbolsDuringAddRemoveAndClearReturnsOnlyAddedSymbols()
    {
        var abc = new HashSet<object> { "A", "B", "C" };
        var results = Race((sub, i) =>
        {
            switch (i % 3)
            {
                case 0:
                    sub.AddSymbols("A", "B", "C");
                    break;
                case 1:
                    sub.RemoveSymbols("A");
                    break;
                default:
                    sub.Clear();
                    break;
            }
        });

        Assert.That(results.Where(r => !r.IsSubsetOf(abc)), Is.Empty);
    }

    private static List<ISet<object>> Race(Action<DXFeedSubscription, int> change)
    {
        using var endpoint = DXEndpoint.Create(DXEndpoint.Role.LocalHub);
        var feed = endpoint.GetFeed();
        var results = new List<ISet<object>>();
        var errors = new List<Exception>();
        for (var round = 0; round < Rounds; ++round)
        {
            using var sub = feed.CreateSubscription(typeof(Quote));
            using var start = new Barrier(3);
            var changer = new Thread(() => Run(start, errors, i => change(sub, i)));
            var reader = new Thread(() => Run(start, errors, _ => results.Add(sub.GetSymbols())));
            changer.Start();
            reader.Start();
            start.SignalAndWait();
            changer.Join();
            reader.Join();
        }

        Assert.That(errors, Is.Empty);
        return results;
    }

    private static void Run(Barrier start, List<Exception> errors, Action<int> call)
    {
        start.SignalAndWait();
        try
        {
            for (var i = 0; i < CallsPerRound; ++i)
            {
                call(i);
            }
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
