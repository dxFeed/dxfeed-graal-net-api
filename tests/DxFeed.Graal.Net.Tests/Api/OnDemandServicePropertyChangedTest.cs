// <copyright file="OnDemandServicePropertyChangedTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using System.ComponentModel;
using DxFeed.Graal.Net.Api;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// Checks the <see cref="OnDemandService.PropertyChanged"/> event without an on-demand server
/// (see <see cref="OnDemandTesting"/>).
/// </summary>
[TestFixture]
[NonParallelizable]
public class OnDemandServicePropertyChangedTest
{
    private static readonly TimeSpan Timeout = OnDemandTesting.Timeout;
    /// <summary>
    /// The time to wait for a notification that must not come after the endpoint is closed: a closed endpoint makes no
    /// more calls, so no later call can serve as a sentinel.
    /// </summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long a handler holds its call after the test started to remove it, so that the removal waits for the call.
    /// </summary>
    private static readonly TimeSpan HeldCall = TimeSpan.FromMilliseconds(100);
    private static readonly DateTimeOffset ReplayTime = OnDemandTesting.ReplayTime;

    private DXEndpoint _endpoint = null!;
    private OnDemandService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _endpoint = Create(Role.OnDemandFeed);
        _service = OnDemandService.GetInstance(_endpoint);
    }

    [TearDown]
    public void TearDown() =>
        _endpoint.Close();

    [Test]
    public void TheChangesComeWithTypedValues()
    {
        var changes = new ConcurrentQueue<OnDemandPropertyChangedEventArgs>();
        _service.PropertyChanged += (sender, e) =>
        {
            if (ReferenceEquals(sender, _service))
            {
                changes.Enqueue((OnDemandPropertyChangedEventArgs)e);
            }
        };

        _endpoint.Connect(OnDemandTesting.Address);
        var supported = FirstOf(changes, nameof(OnDemandService.IsReplaySupported));
        _service.Replay(ReplayTime, 2);
        var replay = FirstOf(changes, nameof(OnDemandService.IsReplay));
        var speed = FirstOf(changes, nameof(OnDemandService.Speed));
        var time = FirstOf(changes, nameof(OnDemandService.Time));

        Assert.Multiple(() =>
        {
            Assert.That((supported.OldValue, supported.NewValue), Is.EqualTo((false, true)));
            Assert.That((replay.OldValue, replay.NewValue), Is.EqualTo((false, true)));
            Assert.That((speed.OldValue, speed.NewValue), Is.EqualTo((0.0, 2.0)));
            Assert.That(time.OldValue, Is.EqualTo(DateTimeOffset.FromUnixTimeMilliseconds(0)));
            Assert.That(time.NewValue, Is.EqualTo(ReplayTime));
        });
    }

    [Test]
    public void TheHandlersRunOnAnotherThread()
    {
        var threads = new BlockingCollection<int>();
        _service.PropertyChanged += (_, _) => threads.Add(Environment.CurrentManagedThreadId);

        _endpoint.Connect(OnDemandTesting.Address);

        var taken = threads.TryTake(out var thread, Timeout);
        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.True, "No change was reported");
            Assert.That(thread, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
        });
    }

    [Test]
    public void AThrowingHandlerDoesNotStopTheOthers()
    {
        var calls = new BlockingCollection<string>();
        var error = new StringWriter();
        var oldError = Console.Error;
        Console.SetError(error);
        try
        {
            _service.PropertyChanged += (_, e) =>
            {
                calls.Add("first " + e.PropertyName);
                throw new InvalidOperationException("the message of the handler");
            };
            _service.PropertyChanged += (_, e) => calls.Add("second " + e.PropertyName);

            OnDemandTesting.ConnectedService(_endpoint);
            Assert.DoesNotThrow(() => _service.Replay(ReplayTime));

            var expected = new[]
            {
                "first IsReplaySupported", "second IsReplaySupported", "first IsReplay", "second IsReplay",
            };
            foreach (var call in expected)
            {
                WaitFor(calls, c => c == call);
            }

            // The running replay reports its time many times a second, and every report throws in the first handler
            // and writes to the error output on the thread of the handlers. The close waits for a call in progress
            // and stops the calls, so nothing writes to the buffer while it is read.
            _endpoint.CloseAndAwaitTermination();
        }
        finally
        {
            Console.SetError(oldError);
        }

        var output = error.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(typeof(InvalidOperationException).FullName));
            Assert.That(output, Does.Not.Contain("the message of the handler"));
        });
    }

    [Test]
    public void AfterTheLastHandlerIsRemovedNothingIsCalledUntilAHandlerIsAdded()
    {
        var removed = new BlockingCollection<string?>();
        PropertyChangedEventHandler handler = (_, e) => removed.Add(e.PropertyName);
        _service.PropertyChanged += handler;
        _service.PropertyChanged -= handler;

        OnDemandTesting.ConnectedService(_endpoint);
        _service.Replay(ReplayTime);
        Assert.That(removed.TryTake(out _, Quiet), Is.False, "A removed handler was called");

        var added = new BlockingCollection<string?>();
        _service.PropertyChanged += (_, e) => added.Add(e.PropertyName);
        _service.StopAndResume();
        WaitFor(added, name => name == nameof(OnDemandService.IsReplay));
        Assert.That(removed, Is.Empty);
    }

    [Test]
    public void AHandlerRemovesItself()
    {
        var calls = new BlockingCollection<string?>();
        PropertyChangedEventHandler? handler = null;
        handler = (_, e) =>
        {
            _service.PropertyChanged -= handler;
            calls.Add(e.PropertyName);
        };
        _service.PropertyChanged += handler;

        OnDemandTesting.ConnectedService(_endpoint);
        Assert.That(calls.TryTake(out _, Timeout), Is.True, "The handler was not called");

        _service.Replay(ReplayTime);
        Assert.That(calls.TryTake(out _, Quiet), Is.False, "The handler was called after it removed itself");
    }

    [Test]
    public void AHandlerChangesTheHandlersWhileTheLastOneIsRemovedOnAnotherThread()
    {
        using var entered = new ManualResetEventSlim();
        using var removing = new ManualResetEventSlim();
        var handlerDone = false;
        PropertyChangedEventHandler other = (_, _) => { };
        PropertyChangedEventHandler handler = (_, _) =>
        {
            if (entered.IsSet)
            {
                return;
            }

            entered.Set();
            removing.Wait(Timeout);
            Thread.Sleep(HeldCall);
            _service.PropertyChanged += other;
            _service.PropertyChanged -= other;
            handlerDone = true;
        };
        _service.PropertyChanged += handler;

        _endpoint.Connect(OnDemandTesting.Address);
        Assert.That(entered.Wait(Timeout), Is.True, "The handler was not called");
        var remove = Task.Run(() =>
        {
            removing.Set();
            _service.PropertyChanged -= handler;
        });

        var removed = remove.Wait(Timeout);
        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.True, "Removing the handler did not finish");
            Assert.That(Volatile.Read(ref handlerDone), Is.True, "The handler did not finish");
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AfterTheEndpointIsClosedNoHandlerIsCalled(bool awaitTermination)
    {
        var calls = 0;
        using var replaying = new ManualResetEventSlim();
        PropertyChangedEventHandler handler = (_, e) =>
        {
            Interlocked.Increment(ref calls);
            if (e.PropertyName == nameof(OnDemandService.IsReplay))
            {
                replaying.Set();
            }
        };
        _service.PropertyChanged += handler;
        OnDemandTesting.ConnectedService(_endpoint);
        _service.Replay(ReplayTime);
        Assert.That(replaying.Wait(Timeout), Is.True, "The replay was not reported");

        // The close waits for a call in progress, and the running replay reports its time many times a second.
        if (awaitTermination)
        {
            _endpoint.CloseAndAwaitTermination();
        }
        else
        {
            _endpoint.Close();
        }

        var callsAtClose = Volatile.Read(ref calls);
        Thread.Sleep(Quiet);

        Assert.Multiple(() =>
        {
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(callsAtClose), "A handler was called after the close");
            Assert.DoesNotThrow(() => _service.PropertyChanged -= handler);
            Assert.DoesNotThrow(() => _service.PropertyChanged += handler);
        });
    }

    private static OnDemandPropertyChangedEventArgs FirstOf(
        ConcurrentQueue<OnDemandPropertyChangedEventArgs> changes,
        string propertyName)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (true)
        {
            var change = changes.FirstOrDefault(e => e.PropertyName == propertyName);
            if (change != null)
            {
                return change;
            }

            Assert.That(DateTime.UtcNow, Is.LessThan(deadline), $"No change of {propertyName} came");
            Thread.Sleep(20);
        }
    }

    private static T WaitFor<T>(BlockingCollection<T> items, Func<T, bool> predicate)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (true)
        {
            var left = deadline - DateTime.UtcNow;
            if (!items.TryTake(out var item, left > TimeSpan.Zero ? left : TimeSpan.Zero))
            {
                break;
            }

            if (predicate(item))
            {
                return item;
            }
        }

        Assert.Fail("The expected change did not come");
        return default!;
    }
}
