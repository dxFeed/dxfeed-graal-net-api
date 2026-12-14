// <copyright file="DXEndpointConnectorListenerTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Endpoint;
using DxFeed.Graal.Net.Native.Features;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// Checks the message connector listener of an endpoint on loopback connections.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DXEndpointConnectorListenerTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    /// <summary>
    /// The time to wait for a call that must not come after the endpoint is closed: a closed endpoint makes no more
    /// calls, so no later call can serve as a sentinel.
    /// </summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long a listener holds its call, so that the close of the endpoint comes during the call.
    /// </summary>
    private static readonly TimeSpan HeldCall = TimeSpan.FromMilliseconds(200);

    private DXEndpoint _publisher = null!;
    private int _port;

    [SetUp]
    public void SetUp()
    {
        _port = TestNetwork.GetFreePort();
        _publisher = Create(Role.Publisher).Connect($":{_port}[bindAddr=127.0.0.1]");
        TestWait.Until(
            () => _publisher.GetConnectors().Any(c => c.State == MessageConnectorState.Connected),
            "the publisher bound its port",
            Timeout);
    }

    [TearDown]
    public void TearDown() =>
        _publisher.Close();

    [Test]
    public void TheListenerSeesTheClientSocketConnect()
    {
        using var feed = Create(Role.Feed);
        var calls = new BlockingCollection<MessageConnectorInfo>();
        feed.AddMessageConnectorListener(calls.Add);

        feed.Connect(Address);

        var connected = WaitFor(calls, c => c.State == MessageConnectorState.Connected);
        Assert.Multiple(() =>
        {
            Assert.That(connected.Kind, Is.EqualTo(MessageConnectorKind.ClientSocket));
            Assert.That(connected.Address, Is.EqualTo(Address));
            Assert.That(connected.IoStatistics, Is.Not.Null);
        });
    }

    [Test]
    public void AListenerAddedTwiceIsCalledTwiceUntilOneIsRemoved()
    {
        using var feed = Create(Role.Feed);
        var sentinel = new BlockingCollection<MessageConnectorInfo>();
        var all = new List<MessageConnectorInfo>();
        MessageConnectorListener listener = connector =>
        {
            lock (all)
            {
                all.Add(connector);
            }
        };
        feed.AddMessageConnectorListener(listener);
        feed.AddMessageConnectorListener(listener);

        // The listeners of a call are called in the order they were added, so the sentinel added last is called after
        // every registration of the listener, also after one of them is removed. It notes how many calls of the
        // listener came before it: a later call may already be under way when the test reads them.
        var before = new List<(MessageConnectorInfo Call, int Count)>();
        feed.AddMessageConnectorListener(connector =>
        {
            lock (all)
            {
                before.Add((connector, all.Count));
            }

            sentinel.Add(connector);
        });
        int Before(MessageConnectorInfo call)
        {
            lock (all)
            {
                return before.First(b => ReferenceEquals(b.Call, call)).Count;
            }
        }

        feed.Connect(Address);
        var connected = WaitFor(sentinel, c => c.State == MessageConnectorState.Connected);
        var twice = Copy(all).Take(Before(connected)).ToList();
        Assert.That(twice, Has.Count.GreaterThanOrEqualTo(2));
        Assert.That(twice.Count % 2, Is.Zero, "Each call gives the listener the same snapshot twice");
        for (var i = 0; i < twice.Count; i += 2)
        {
            Assert.That(twice[i], Is.SameAs(twice[i + 1]));
        }

        feed.RemoveMessageConnectorListener(listener);
        feed.Disconnect();

        // The calls are made one after another: when the sentinel sees the disconnection, the calls made before the
        // removal are over.
        var removed = Before(WaitFor(sentinel, c => c.State != MessageConnectorState.Connected));
        feed.Connect(Address);
        var reconnected = Before(WaitFor(sentinel, c => c.State == MessageConnectorState.Connected));
        var once = Copy(all).Take(reconnected).Skip(removed).ToList();
        Assert.That(once, Is.Not.Empty);
        for (var i = 1; i < once.Count; ++i)
        {
            Assert.That(once[i], Is.Not.SameAs(once[i - 1]));
        }
    }

    [Test]
    public void ARemovedListenerIsNotCalled()
    {
        using var feed = Create(Role.Feed);
        var calls = new BlockingCollection<MessageConnectorInfo>();
        var sentinel = new BlockingCollection<MessageConnectorInfo>();
        MessageConnectorListener listener = calls.Add;
        feed.AddMessageConnectorListener(listener);
        feed.AddMessageConnectorListener(sentinel.Add);
        feed.Connect(Address);
        WaitFor(sentinel, c => c.State == MessageConnectorState.Connected);

        feed.RemoveMessageConnectorListener(listener);
        Drain(calls);
        feed.Disconnect();

        // The listeners of a call are called in the order they were added, so the removed one would come first.
        WaitFor(sentinel, c => c.State != MessageConnectorState.Connected);
        Assert.That(calls, Is.Empty);
    }

    [Test]
    public void AListenerMayRemoveItselfAndCallTheEndpoint()
    {
        using var feed = Create(Role.Feed);
        var done = new ManualResetEventSlim();
        var results = new ConcurrentQueue<object?>();
        var calls = 0;
        MessageConnectorListener? listener = null;
        listener = connector =>
        {
            Interlocked.Increment(ref calls);
            if (connector.State != MessageConnectorState.Connected)
            {
                return;
            }

            try
            {
                results.Enqueue(feed.GetConnectors());
                results.Enqueue(feed.GetLastConnectionError());
                results.Enqueue(feed.GetState());
                feed.RemoveMessageConnectorListener(listener!);
            }
            catch (Exception e)
            {
                results.Enqueue(e);
            }
            finally
            {
                done.Set();
            }
        };
        var sentinel = new BlockingCollection<MessageConnectorInfo>();
        feed.AddMessageConnectorListener(listener);
        feed.AddMessageConnectorListener(sentinel.Add);

        feed.Connect(Address);

        Assert.That(done.Wait(Timeout), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(results.OfType<Exception>(), Is.Empty);
            Assert.That(results.OfType<IReadOnlyList<MessageConnectorInfo>>().Single(), Has.Count.EqualTo(1));
        });
        WaitFor(sentinel, c => c.State == MessageConnectorState.Connected);
        var callsAfterRemove = Volatile.Read(ref calls);
        feed.Disconnect();
        WaitFor(sentinel, c => c.State != MessageConnectorState.Connected);
        Assert.That(Volatile.Read(ref calls), Is.EqualTo(callsAfterRemove));
    }

    [Test]
    public void AThrowingListenerDoesNotStopTheOthers()
    {
        using var feed = Create(Role.Feed);
        var calls = new BlockingCollection<MessageConnectorInfo>();
        var error = CaptureError("listener failure", () =>
        {
            feed.AddMessageConnectorListener(_ => throw new InvalidOperationException("listener failure"));
            feed.AddMessageConnectorListener(calls.Add);
            feed.Connect(Address);
            WaitFor(calls, c => c.State == MessageConnectorState.Connected);
            feed.Disconnect();
            WaitFor(calls, c => c.State != MessageConnectorState.Connected);
        });

        Assert.That(error, Does.Contain("Exception in a message connector listener: System.InvalidOperationException"));
        Assert.That(error, Does.Not.Contain("listener failure"), "The message of the exception is not printed");
    }

    [Test]
    public void AFailedSnapshotIsReportedAndLaterCallsStillCome()
    {
        using var feed = Create(Role.Feed);
        var calls = new BlockingCollection<MessageConnectorInfo>();
        var reads = 0;
        var error = CaptureError("snapshot failure", () =>
        {
            feed.AddMessageConnectorListener(
                calls.Add,
                FeatureNative.Default,
                (thread, connector) => Interlocked.Increment(ref reads) == 1
                    ? throw new InvalidOperationException("snapshot failure")
                    : MessageConnectorNative.ReadConnector(thread, connector, true, true));
            feed.Connect(Address);

            // Fast changes may come as one call: the connecting and the connected states of a loopback connection
            // often do, and then the failed snapshot was the only call. A new connection after it makes the later
            // calls; Reconnect() would wait for the reconnect delay.
            TestWait.Until(() => Volatile.Read(ref reads) > 0, "the listener was called", Timeout);

            feed.Disconnect();
            feed.Connect(Address);
            WaitFor(calls, c => c.State == MessageConnectorState.Connected);
        });

        Assert.That(error, Does.Contain("Exception in a message connector listener: System.InvalidOperationException"));
        Assert.That(error, Does.Not.Contain("snapshot failure"), "The message of the exception is not printed");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void CloseDuringACallThatAddsAListenerDoesNotHang(bool awaitTermination)
    {
        var feed = Create(Role.Feed);
        var entered = new ManualResetEventSlim();
        var closed = 0;
        var callsAfterClose = 0;
        feed.AddMessageConnectorListener(_ =>
        {
            if (Volatile.Read(ref closed) == 1)
            {
                Interlocked.Increment(ref callsAfterClose);
            }

            entered.Set();
            Thread.Sleep(HeldCall);
            feed.AddMessageConnectorListener(_ =>
            {
                if (Volatile.Read(ref closed) == 1)
                {
                    Interlocked.Increment(ref callsAfterClose);
                }
            });
        });
        feed.Connect(Address);
        Assert.That(entered.Wait(Timeout), Is.True);

        var close = Task.Run(() =>
        {
            if (awaitTermination)
            {
                feed.CloseAndAwaitTermination();
            }
            else
            {
                feed.Close();
            }

            Volatile.Write(ref closed, 1);
        });

        Assert.That(close.Wait(Timeout), Is.True, "The close did not return");
        Thread.Sleep(Quiet);
        Assert.That(Volatile.Read(ref callsAfterClose), Is.Zero);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AListenerMayCloseItsEndpoint(bool awaitTermination)
    {
        var feed = Create(Role.Feed);
        var closed = new ManualResetEventSlim();
        MessageConnectorInfo? closedAt = null;
        var callsOfTheNextListener = new ConcurrentQueue<MessageConnectorInfo>();
        feed.AddMessageConnectorListener(connector =>
        {
            if (connector.State != MessageConnectorState.Connected || closedAt != null)
            {
                return;
            }

            closedAt = connector;
            if (awaitTermination)
            {
                feed.CloseAndAwaitTermination();
            }
            else
            {
                feed.Close();
            }

            closed.Set();
        });
        feed.AddMessageConnectorListener(callsOfTheNextListener.Enqueue);

        feed.Connect(Address);

        Assert.Multiple(() =>
        {
            Assert.That(closed.Wait(Timeout), Is.True, "The close in the listener did not return");
            Assert.That(callsOfTheNextListener, Has.None.SameAs(closedAt), "A listener was called after the close");
        });

        // The thread of the native library that calls the listeners is not stuck.
        using var other = Create(Role.Feed);
        var calls = new BlockingCollection<MessageConnectorInfo>();
        other.AddMessageConnectorListener(calls.Add);
        other.Connect(Address);
        WaitFor(calls, c => c.State == MessageConnectorState.Connected);
    }

    [Test]
    public void AListenerAddedAfterCloseDoesNotKeepTheEndpointAlive()
    {
        var weak = AddListenerAfterClose();
        for (var i = 0; i < 10 && weak.IsAlive; ++i)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.That(weak.IsAlive, Is.False);
    }

    [Test]
    public void AClosedEndpointWithAListenerIsCollectable()
    {
        var weak = CreateClosedEndpointWithListener(Address);
        for (var i = 0; i < 10 && weak.IsAlive; ++i)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.That(weak.IsAlive, Is.False);
    }

    [Test]
    public void TheListenerChecksItsFeatures()
    {
        using var feed = Create(Role.Feed);
        var none = new FeatureNative(_ => false);
        var otherRevision = new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision + 1);
        MessageConnectorListener listener = _ => { };

        Assert.Multiple(() =>
        {
            Assert.That(
                () => feed.AddMessageConnectorListener(listener, none),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("message_connectors"));
            Assert.That(
                () => feed.RemoveMessageConnectorListener(listener, none),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("message_connectors"));
            Assert.That(
                () => feed.AddMessageConnectorListener(listener, otherRevision),
                Throws.TypeOf<NotSupportedException>().With.Message.Contains("revision"));
            Assert.That(
                () => feed.AddMessageConnectorListener(null!),
                Throws.TypeOf<ArgumentNullException>());
        });
    }

    private string Address => $"127.0.0.1:{_port}";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateClosedEndpointWithListener(string address)
    {
        var feed = Create(Role.Feed);
        feed.AddMessageConnectorListener(_ => feed.GetState());
        feed.Connect(address);
        feed.Close();
        return new WeakReference(feed);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddListenerAfterClose()
    {
        var feed = Create(Role.Feed);
        feed.Close();
        MessageConnectorListener listener = _ => feed.GetState();
        Assert.That(() => feed.AddMessageConnectorListener(listener), Throws.Nothing);
        Assert.That(() => feed.RemoveMessageConnectorListener(_ => { }), Throws.Nothing);
        return new WeakReference(feed);
    }

    private static MessageConnectorInfo WaitFor(
        BlockingCollection<MessageConnectorInfo> calls,
        Func<MessageConnectorInfo, bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        var seen = new List<MessageConnectorInfo>();
        while (stopwatch.Elapsed < Timeout)
        {
            if (calls.TryTake(out var call, TimeSpan.FromMilliseconds(100)))
            {
                seen.Add(call);
                if (condition(call))
                {
                    return call;
                }
            }
        }

        Assert.Fail($"No expected call in {Timeout}; calls: " + string.Join("; ", seen.Select(c => c.State)));
        return null!;
    }

    private static List<MessageConnectorInfo> Copy(List<MessageConnectorInfo> list)
    {
        lock (list)
        {
            return list.ToList();
        }
    }

    private static List<MessageConnectorInfo> Drain(BlockingCollection<MessageConnectorInfo> calls)
    {
        var drained = new List<MessageConnectorInfo>();
        while (calls.TryTake(out var call))
        {
            drained.Add(call);
        }

        return drained;
    }

    /// <summary>
    /// Runs the action and returns what was written to the standard error until the expected text came: the listeners
    /// report their failures on the thread of the calls.
    /// </summary>
    private static string CaptureError(string expected, Action action)
    {
        var original = Console.Error;
        using var writer = new StringWriter();
        var synchronized = TextWriter.Synchronized(writer);
        Console.SetError(synchronized);

        // The synchronized writer locks itself while it writes.
        string Written()
        {
            lock (synchronized)
            {
                return writer.ToString();
            }
        }

        try
        {
            action();
            TestWait.Until(() => Written().Contains(expected), "the error output: " + expected, Timeout);
        }
        finally
        {
            Console.SetError(original);
        }

        return Written();
    }
}
