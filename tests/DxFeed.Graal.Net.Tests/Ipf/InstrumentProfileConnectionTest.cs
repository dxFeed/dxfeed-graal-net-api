// <copyright file="InstrumentProfileConnectionTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Ipf.Live;
using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Ipf.Live.InstrumentProfileConnection;

namespace DxFeed.Graal.Net.Tests.Ipf;

[TestFixture]
public class InstrumentProfileConnectionTest
{
    private static readonly string TestIpf = Path.Combine(TestContext.CurrentContext.TestDirectory, "ipf.txt");
    private static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(30);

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

    [Test]
    public void ConnectionToAFileGoesToCompletedAndNotifiesTheTransitionsInOrder()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        var transitions = new ConcurrentQueue<(State Old, State New)>();
        connection.AddStateChangeListener((oldState, newState) => transitions.Enqueue((oldState, newState)));

        try
        {
            Assert.That(connection.GetState(), Is.EqualTo(State.NotConnected));
            connection.Start();

            // The listener added first is notified before WaitUntilCompleted, which waits with a listener of its own.
            Assert.That(connection.WaitUntilCompleted(CompletionTimeout), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(connection.GetState(), Is.EqualTo(State.Completed));
                Assert.That(connection.WaitUntilCompleted(TimeSpan.Zero), Is.True);
                Assert.That(transitions, Is.EqualTo(new[]
                {
                    (State.NotConnected, State.Connecting),
                    (State.Connecting, State.Connected),
                    (State.Connected, State.Completed),
                }));
            });
        }
        finally
        {
            connection.Close();
        }

        // The close notifies the listener on the closing thread before it returns, then removes it.
        Assert.Multiple(() =>
        {
            Assert.That(connection.GetState(), Is.EqualTo(State.Closed));
            Assert.That(transitions.Last(), Is.EqualTo((State.Completed, State.Closed)));
            Assert.That(transitions, Has.Count.EqualTo(4));
        });
    }

    [Test]
    public void WaitUntilCompletedReturnsFalseOnTimeoutForAConnectionThatWasNotStarted()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(connection.WaitUntilCompleted(TimeSpan.FromMilliseconds(100)), Is.False);
                Assert.That(connection.WaitUntilCompleted(TimeSpan.Zero), Is.False);
                Assert.That(connection.GetState(), Is.EqualTo(State.NotConnected));
            });
        }
        finally
        {
            connection.Close();
        }
    }

    [Test]
    public void WaitUntilCompletedReturnsFalseAtOnceForAClosedConnection()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        connection.Close();
        connection.Close();

        Assert.Multiple(() =>
        {
            Assert.That(connection.GetState(), Is.EqualTo(State.Closed));
            Assert.That(connection.WaitUntilCompleted(Timeout.InfiniteTimeSpan), Is.False);
        });
    }

    [Test]
    public void WaitUntilCompletedRejectsANegativeTimeout()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        try
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                connection.WaitUntilCompleted(TimeSpan.FromMilliseconds(-2)));
        }
        finally
        {
            connection.Close();
        }
    }

    [Test]
    public void RemovedStateListenerIsNotNotifiedAndAListenerAddedTwiceIsNotifiedTwice()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        var removedCalls = 0;
        var twiceCalls = 0;
        StateChangeListener removed = (_, _) => Interlocked.Increment(ref removedCalls);
        StateChangeListener twice = (_, _) => Interlocked.Increment(ref twiceCalls);
        connection.AddStateChangeListener(removed);
        connection.AddStateChangeListener(twice);
        connection.AddStateChangeListener(twice);
        connection.RemoveStateChangeListener(removed);
        connection.RemoveStateChangeListener(removed);
        connection.RemoveStateChangeListener((_, _) => { });

        // A close from NotConnected is one transition, notified on this thread before Close returns.
        connection.Close();

        Assert.Multiple(() =>
        {
            Assert.That(Volatile.Read(ref removedCalls), Is.Zero);
            Assert.That(Volatile.Read(ref twiceCalls), Is.EqualTo(2));
        });
    }

    [Test]
    public void ThrowingStateListenerDoesNotStopTheConnectionOrTheOtherListeners()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        var states = new ConcurrentQueue<State>();
        connection.AddStateChangeListener((_, _) => throw new InvalidOperationException("listener failure"));
        connection.AddStateChangeListener((_, newState) => states.Enqueue(newState));

        try
        {
            connection.Start();
            Assert.That(connection.WaitUntilCompleted(CompletionTimeout), Is.True);
        }
        finally
        {
            connection.Close();
        }

        Assert.That(states, Is.EqualTo(new[] { State.Connecting, State.Connected, State.Completed, State.Closed }));
    }

    [Test]
    [NonParallelizable] // Swaps the listener of the logging facade.
    public void ExceptionOfStateListenerIsLoggedWithoutItsMessage()
    {
        var entries = new ConcurrentQueue<LogEntry>();
        var previous = Log.Listener;
        Log.Listener = entries.Enqueue;
        try
        {
            var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
            connection.AddStateChangeListener((_, _) => throw new InvalidOperationException("listener failure"));
            connection.Start();
            Assert.That(connection.WaitUntilCompleted(CompletionTimeout), Is.True);
            connection.Close();
        }
        finally
        {
            Log.Listener = previous;
        }

        var ours = entries
            .Where(e => e.Message.StartsWith(
                "Exception in user InstrumentProfileConnection.StateChangeListener",
                StringComparison.Ordinal))
            .ToList();
        Assert.Multiple(() =>
        {
            // Connecting, Connected, Completed and Closed.
            Assert.That(ours, Has.Count.EqualTo(4));
            Assert.That(ours.Select(e => e.Level), Is.All.EqualTo(LoggingLevel.Error));
            Assert.That(
                ours.Select(e => e.ExceptionClassName),
                Is.All.EqualTo(typeof(InvalidOperationException).FullName));
            Assert.That(ours.Select(e => e.ExceptionStackTrace), Is.All.Not.Empty);
            Assert.That(
                ours.Select(e => e.Message + e.ExceptionStackTrace),
                Is.All.Not.Contain("listener failure"),
                "The message of the exception is not logged");
        });
    }

    [Test]
    public void StateListenerAddedAfterCloseIsIgnored()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        connection.Close();
        var calls = 0;
        StateChangeListener listener = (_, _) => Interlocked.Increment(ref calls);

        connection.AddStateChangeListener(listener);
        connection.Close();
        connection.RemoveStateChangeListener(listener);

        Assert.That(Volatile.Read(ref calls), Is.Zero);
    }

    [Test]
    public void StateListenerMayAddAndRemoveListenersOfItsConnection()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        var lateStates = new ConcurrentQueue<State>();
        StateChangeListener late = (_, newState) => lateStates.Enqueue(newState);
        StateChangeListener? self = null;
        self = (_, newState) =>
        {
            if (newState == State.Connected)
            {
                connection.AddStateChangeListener(late);
                connection.RemoveStateChangeListener(self!);
            }
        };
        connection.AddStateChangeListener(self);

        try
        {
            connection.Start();
            Assert.That(connection.WaitUntilCompleted(CompletionTimeout), Is.True);
        }
        finally
        {
            connection.Close();
        }

        Assert.That(lateStates, Is.EqualTo(new[] { State.Completed, State.Closed }));
    }

    [Test]
    public void StateListenerMayCloseItsConnection()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        var states = new ConcurrentQueue<State>();
        connection.AddStateChangeListener((_, newState) =>
        {
            states.Enqueue(newState);
            if (newState == State.Connected)
            {
                connection.Close();
            }
        });

        try
        {
            connection.Start();
            Assert.That(connection.WaitUntilCompleted(CompletionTimeout), Is.False);
        }
        finally
        {
            connection.Close();
        }

        Assert.Multiple(() =>
        {
            Assert.That(connection.GetState(), Is.EqualTo(State.Closed));
            Assert.That(states, Is.EqualTo(new[] { State.Connecting, State.Connected, State.Closed }));
        });
    }

    [Test]
    public void NullStateListenerThrows()
    {
        var connection = InstrumentProfileConnection.CreateConnection(TestIpf, new InstrumentProfileCollector());
        try
        {
            Assert.Multiple(() =>
            {
                Assert.Throws<ArgumentNullException>(() => connection.AddStateChangeListener(null!));
                Assert.Throws<ArgumentNullException>(() => connection.RemoveStateChangeListener(null!));
            });
        }
        finally
        {
            connection.Close();
        }
    }
}
