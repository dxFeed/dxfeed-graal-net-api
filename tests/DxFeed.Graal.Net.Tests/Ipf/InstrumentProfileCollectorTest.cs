// <copyright file="InstrumentProfileCollectorTest.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Globalization;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Ipf.Live;
using DxFeed.Graal.Net.Native.Executors;

namespace DxFeed.Graal.Net.Tests.Ipf;

[TestFixture]
public class InstrumentProfileCollectorTests
{
    private static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(30);

    private InstrumentProfileCollector collector;

    [SetUp]
    public void SetUp() =>
        collector = new InstrumentProfileCollector();

    [Test]
    public void TestUpdateRemoved()
    {
        var update0 = collector.GetLastUpdateTime();
        AssertViewIdentities(); // empty

        // first instrument
        var i1 = new InstrumentProfile();
        RandomInstrument(i1, 20140618);
        collector.UpdateInstrumentProfile(i1);
        var update1 = collector.GetLastUpdateTime();
        Assert.That(update1, Is.GreaterThan(update0));
        AssertViewIdentities(i1);

        // second instrument has same symbol but "REMOVED" type
        var i2 = new InstrumentProfile();
        RandomInstrument(i2, 20140618);
        i2.Type = InstrumentProfileType.REMOVED.Name;
        collector.UpdateInstrumentProfile(i2);
        var update2 = collector.GetLastUpdateTime();
        Assert.That(update2, Is.GreaterThan(update1));
        AssertViewIdentities(); // becomes empty

        // removed again (nothing shall change)
        var i3 = new InstrumentProfile();
        RandomInstrument(i3, 20140618);
        i3.Type = InstrumentProfileType.REMOVED.Name;
        collector.UpdateInstrumentProfile(i3);
        var update3 = collector.GetLastUpdateTime();
        Assert.That(update3, Is.EqualTo(update2));
        AssertViewIdentities(); // becomes empty
    }

    [Test]
    public void OneListenerOnTwoCollectorsIsNotifiedByBoth()
    {
        var a = new InstrumentProfileCollector();
        var b = new InstrumentProfileCollector();
        var recorder = new Recorder();
        a.AddUpdateListener(recorder.Listener);
        b.AddUpdateListener(recorder.Listener);

        a.UpdateInstrumentProfile(Profile("A1"));
        b.UpdateInstrumentProfile(Profile("B1"));
        recorder.WaitFor("A1");
        recorder.WaitFor("B1");

        // Removing the listener from B leaves A notifying it.
        b.RemoveUpdateListener(recorder.Listener);
        b.UpdateInstrumentProfile(Profile("B2"));
        a.UpdateInstrumentProfile(Profile("A2"));
        recorder.WaitFor("A2");
        AssertNotNotified(b, recorder, "B2");

        // Removing it from A stops A.
        a.RemoveUpdateListener(recorder.Listener);
        a.UpdateInstrumentProfile(Profile("A3"));
        AssertNotNotified(a, recorder, "A3");
    }

    [Test]
    public void RemovedListenerIsNotNotifiedAndCanBeAddedAgain()
    {
        var recorder = new Recorder();
        collector.AddUpdateListener(recorder.Listener);
        collector.UpdateInstrumentProfile(Profile("S1"));
        recorder.WaitFor("S1");

        collector.RemoveUpdateListener(recorder.Listener);
        collector.UpdateInstrumentProfile(Profile("S2"));
        AssertNotNotified(collector, recorder, "S2");

        // Added again, the listener receives the snapshot and then the updates.
        collector.AddUpdateListener(recorder.Listener);
        recorder.WaitFor("S2");
        collector.UpdateInstrumentProfile(Profile("S3"));
        recorder.WaitFor("S3");
        Assert.That(recorder.Count("S3"), Is.EqualTo(1));
    }

    [Test]
    public void ListenerAddedTwiceIsNotifiedTwiceUntilRemovedTwice()
    {
        // As InstrumentProfileCollector.addUpdateListener in Java: every addition is a registration of its own.
        var recorder = new Recorder();
        collector.AddUpdateListener(recorder.Listener);
        collector.AddUpdateListener(recorder.Listener);
        collector.UpdateInstrumentProfile(Profile("S1"));
        recorder.WaitFor("S1", 2);

        collector.RemoveUpdateListener(recorder.Listener);
        collector.UpdateInstrumentProfile(Profile("S2"));
        recorder.WaitFor("S2");
        AssertNotNotified(collector, recorder, "S2", 1);

        collector.RemoveUpdateListener(recorder.Listener);
        collector.UpdateInstrumentProfile(Profile("S3"));
        AssertNotNotified(collector, recorder, "S3");
    }

    [Test]
    public void ListenerIsRemovedByAnEqualDelegate()
    {
        var recorder = new Recorder();
        collector.AddUpdateListener(recorder.OnUpdate);
        collector.UpdateInstrumentProfile(Profile("S1"));
        recorder.WaitFor("S1");

        collector.RemoveUpdateListener(recorder.OnUpdate); // another delegate instance of the same method
        collector.UpdateInstrumentProfile(Profile("S2"));
        AssertNotNotified(collector, recorder, "S2");
    }

    [Test]
    public void RemovingAListenerThatWasNotAddedDoesNothing()
    {
        var recorder = new Recorder();
        Assert.DoesNotThrow(() => collector.RemoveUpdateListener(recorder.Listener));
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => collector.AddUpdateListener(null!));
            Assert.Throws<ArgumentNullException>(() => collector.RemoveUpdateListener(null!));
        });
    }

    [Test]
    public void RemoveGenerationsRemovesOnlyTheProfilesOfTheGivenGenerations()
    {
        var feedA = new InstrumentProfileGeneration();
        var feedB = new InstrumentProfileGeneration();
        var recorder = new Recorder();
        collector.AddUpdateListener(recorder.Listener);
        collector.UpdateInstrumentProfiles(new[] { Profile("A1"), Profile("A2") }, feedA);
        collector.UpdateInstrumentProfiles(new[] { Profile("B1") }, feedB);
        collector.UpdateInstrumentProfiles(new[] { Profile("N1") }, null);
        collector.UpdateInstrumentProfile(Profile("N2"));
        recorder.WaitFor("N2");
        var beforeRemoval = collector.GetLastUpdateTime();

        collector.RemoveGenerations(new[] { feedA });

        // The removal is notified as profiles of the REMOVED type.
        recorder.WaitFor("A1", 2);
        recorder.WaitFor("A2", 2);
        Assert.Multiple(() =>
        {
            Assert.That(ViewSymbols(), Is.EquivalentTo(new[] { "B1", "N1", "N2" }));
            Assert.That(collector.GetLastUpdateTime(), Is.GreaterThanOrEqualTo(beforeRemoval));
        });

        // A generation that has no profiles anymore, an empty set and a new generation change nothing.
        collector.RemoveGenerations(new[] { feedA, new InstrumentProfileGeneration() });
        collector.RemoveGenerations(Array.Empty<InstrumentProfileGeneration>());
        Assert.That(ViewSymbols(), Is.EquivalentTo(new[] { "B1", "N1", "N2" }));

        collector.RemoveGenerations(new HashSet<InstrumentProfileGeneration> { feedB });
        Assert.That(ViewSymbols(), Is.EquivalentTo(new[] { "N1", "N2" }));
    }

    [Test]
    public void UpdateOfOneProfileKeepsItsCustomFields()
    {
        var profile = Profile("S1");
        profile.SetField("MYFIELD", "single");
        collector.UpdateInstrumentProfile(profile);
        var other = Profile("S2");
        other.SetField("MYFIELD", "list");
        collector.UpdateInstrumentProfiles(new[] { other }, null);

        var fields = collector.View().ToDictionary(ip => ip.Symbol, ip => ip.GetField("MYFIELD"));
        Assert.That(fields, Is.EquivalentTo(new Dictionary<string, string> { ["S1"] = "single", ["S2"] = "list" }));
        Assert.Throws<ArgumentNullException>(() => collector.UpdateInstrumentProfile(null!));
    }

    [Test]
    public void AProfileUpdatedAgainGetsTheNewGeneration()
    {
        var first = new InstrumentProfileGeneration();
        var second = new InstrumentProfileGeneration();
        collector.UpdateInstrumentProfiles(new[] { Profile("S1"), Profile("S2") }, first);
        var changed = Profile("S1");
        changed.Description = "changed";
        collector.UpdateInstrumentProfiles(new[] { changed }, second);

        collector.RemoveGenerations(new[] { first });
        Assert.That(ViewSymbols(), Is.EquivalentTo(new[] { "S1" }));

        // A profile without a generation is not removed by any generation.
        collector.UpdateInstrumentProfiles(new[] { Profile("S1") }, null);
        collector.RemoveGenerations(new[] { second });
        Assert.That(ViewSymbols(), Is.EquivalentTo(new[] { "S1" }));
    }

    [Test]
    public void OneGenerationServesTwoCollectors()
    {
        var other = new InstrumentProfileCollector();
        var generation = new InstrumentProfileGeneration();
        collector.UpdateInstrumentProfiles(new[] { Profile("S1") }, generation);
        other.UpdateInstrumentProfiles(new[] { Profile("S1"), Profile("S2") }, generation);

        other.RemoveGenerations(new[] { generation });

        Assert.Multiple(() =>
        {
            Assert.That(ViewSymbols(), Is.EquivalentTo(new[] { "S1" }));
            Assert.That(other.View(), Is.Empty);
        });
    }

    [Test]
    public void GenerationsAndProfileListsAreChecked()
    {
        var generation = new InstrumentProfileGeneration();
        collector.UpdateInstrumentProfiles(Array.Empty<InstrumentProfile>(), generation);
        Assert.Multiple(() =>
        {
            Assert.That(collector.View(), Is.Empty);
            Assert.That(generation, Is.Not.EqualTo(new InstrumentProfileGeneration()));
            Assert.Throws<ArgumentNullException>(() => collector.UpdateInstrumentProfiles(null!, generation));
            Assert.Throws<ArgumentException>(() =>
                collector.UpdateInstrumentProfiles(new[] { Profile("S1"), null! }, generation));
            Assert.Throws<ArgumentNullException>(() => collector.RemoveGenerations(null!));
            Assert.Throws<ArgumentException>(() => collector.RemoveGenerations(new[] { generation, null! }));
            Assert.Throws<ArgumentNullException>(() => collector.SetExecutor(null!));
        });

        // A list with null applies no profile.
        Assert.That(collector.View(), Is.Empty);
    }

    [Test]
    public void WithAnInPlaceExecutorTheListenersAreNotifiedOnlyWhenItRuns()
    {
        using var executor = InPlaceExecutor.Create();
        collector.SetExecutor(executor);
        var recorder = new Recorder();
        var threads = new List<int>();
        collector.AddUpdateListener(recorder.Listener);
        collector.AddUpdateListener(_ =>
        {
            lock (threads)
            {
                threads.Add(Environment.CurrentManagedThreadId);
            }
        });

        collector.UpdateInstrumentProfiles(new[] { Profile("S1") }, null);
        Thread.Sleep(200);
        Assert.That(recorder.Count("S1"), Is.Zero);

        executor.ProcessAllPendingTasks();

        Assert.Multiple(() =>
        {
            Assert.That(recorder.Count("S1"), Is.EqualTo(1));
            lock (threads)
            {
                Assert.That(threads, Is.EqualTo(new[] { Environment.CurrentManagedThreadId }));
            }
        });
    }

    [Test]
    public void ListenerMayAddAListenerWhileItIsRemovedOnAnotherThread()
    {
        // The removal waits for the notification in progress, and the notification adds a listener: the removal
        // must not hold the lock of the listeners while it waits.
        var other = new Recorder();
        using var notified = new ManualResetEventSlim();
        using var removing = new ManualResetEventSlim();
        InstrumentProfileUpdateListener listener = _ =>
        {
            notified.Set();
            removing.Wait(NotificationTimeout);
            Thread.Sleep(200); // lets the removal reach the wait for this notification
            collector.AddUpdateListener(other.Listener);
        };
        collector.AddUpdateListener(listener);
        collector.UpdateInstrumentProfile(Profile("S1"));
        Assert.That(notified.Wait(NotificationTimeout), Is.True);

        var removal = Task.Run(() =>
        {
            removing.Set();
            collector.RemoveUpdateListener(listener);
        });

        Assert.That(removal.Wait(NotificationTimeout), Is.True, "The removal and the notification deadlocked");
        other.WaitFor("S1");
    }

    private static InstrumentProfile Profile(string symbol) =>
        new() { Symbol = symbol, Type = "STOCK" };

    /// <summary>
    /// Asserts that the recorder received the symbol the given number of times and no more. A collector notifies its
    /// listeners in the order they were added, one after another, so once a sentinel listener added last has
    /// received the symbol, every notification of the recorder with it has run.
    /// </summary>
    private static void AssertNotNotified(
        InstrumentProfileCollector target,
        Recorder recorder,
        string symbol,
        int expected = 0)
    {
        var sentinel = new Recorder();
        target.AddUpdateListener(sentinel.Listener);
        try
        {
            sentinel.WaitFor(symbol);
            Assert.That(recorder.Count(symbol), Is.EqualTo(expected), symbol);
        }
        finally
        {
            target.RemoveUpdateListener(sentinel.Listener);
        }
    }

    private static void RandomInstrument(InstrumentProfile ip, long seed)
    {
        var r = new Random((int)seed);
        ip.Symbol = r.Next(10000).ToString(CultureInfo.InvariantCulture);
    }

    private List<string> ViewSymbols() =>
        collector.View().Select(profile => profile.Symbol).ToList();

    private void AssertViewIdentities(params InstrumentProfile[] ips)
    {
        var expected = new HashSet<InstrumentProfile>(ips);
        var actual = new HashSet<InstrumentProfile>();
        foreach (var instrument in collector.View())
        {
            Assert.That(instrument.Type, Is.Not.EqualTo(InstrumentProfileType.REMOVED.Name));
            actual.Add(instrument);
        }

        Assert.That(expected, Is.EqualTo(actual));
    }

    private sealed class Recorder
    {
        private readonly List<string> symbols = new();

        public Recorder() =>
            Listener = OnUpdate;

        public InstrumentProfileUpdateListener Listener { get; }

        public void OnUpdate(List<InstrumentProfile> profiles)
        {
            lock (symbols)
            {
                symbols.AddRange(profiles.Select(p => p.Symbol));
                Monitor.PulseAll(symbols);
            }
        }

        public int Count(string symbol)
        {
            lock (symbols)
            {
                return symbols.Count(s => s == symbol);
            }
        }

        public void WaitFor(string symbol, int times = 1)
        {
            var deadline = DateTime.UtcNow + NotificationTimeout;
            lock (symbols)
            {
                while (symbols.Count(s => s == symbol) < times)
                {
                    var left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(symbols, left))
                    {
                        Assert.Fail($"{symbol} was not received {times} time(s) in {NotificationTimeout}");
                    }
                }
            }
        }
    }
}
