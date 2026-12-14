// <copyright file="EventQueueReadySignalTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Api.DXEndpoint.Role;

// The test project also targets .NET Framework, which has no LibraryImport.
#pragma warning disable SYSLIB1054

namespace DxFeed.Graal.Net.Tests.Api;

[TestFixture]
public class EventQueueReadySignalTest
{
    private const uint DuplicateSameAccess = 2;

    // The pseudo handle of the current process.
    private static readonly IntPtr Self = new(-1);

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    [TestCase(nameof(EventQueue.SetReadySignal), typeof(EventWaitHandle))]
    [TestCase(nameof(EventQueue.SetReadySignal), typeof(int))]
    [TestCase(nameof(EventQueue.ClearReadySignal))]
    public void TheMethodIsExperimental(string name, params Type[] parameters)
    {
        var method = typeof(EventQueue).GetMethod(name, parameters);
        var attribute = method!.GetCustomAttributesData().SingleOrDefault(a =>
            a.AttributeType.FullName == "System.Diagnostics.CodeAnalysis.ExperimentalAttribute");

        Assert.That(attribute, Is.Not.Null, "No experimental attribute");
        Assert.That(attribute!.ConstructorArguments.Single().Value, Is.EqualTo("DXFEED0001"));
    }

    [Test]
    public void AWindowsEventIsSignalledWhenEventsArriveAndAPollTakesThem()
    {
        IgnoreUnlessWindows();
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var signal = new AutoResetEvent(false);
        using var queue = EventQueue.CreateShared();
        queue.Attach(sub, 5);
        queue.SetReadySignal(signal);
        sub.AddSymbols("A");

        endpoint.GetPublisher().PublishEvents(Sales("A", 1, 2));

        Assert.That(PollOnSignal(queue, () => signal.WaitOne(Wait), 2).Select(e => e.Tag), Is.EqualTo(new[] { 5L, 5L }));
    }

    [Test]
    public void PendingEventsAreSignalledWhenTheSignalIsSet()
    {
        IgnoreUnlessWindows();
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var first = new AutoResetEvent(false);
        using var second = new AutoResetEvent(false);
        using var queue = new EventQueue(sub);
        queue.SetReadySignal(first);
        sub.AddSymbols("A");
        endpoint.GetPublisher().PublishEvents(Sales("A", 1));

        // The first signal proves that the event is pending; no poll has taken it.
        Assert.That(first.WaitOne(Wait), Is.True);
        queue.SetReadySignal(second);

        Assert.Multiple(() =>
        {
            Assert.That(second.WaitOne(0), Is.True, "The pending event is signalled before the method returns");
            Assert.That(queue.Poll(TimeSpan.Zero, 0), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void DisposingTheQueueSignalsOnceMore()
    {
        IgnoreUnlessWindows();
        using var signal = new AutoResetEvent(false);
        var queue = EventQueue.CreateShared();
        queue.SetReadySignal(signal);
        signal.WaitOne(0);

        queue.Dispose();

        Assert.That(signal.WaitOne(Wait), Is.True);
    }

    [Test]
    public void ClosingTheSubscriptionOfABoundQueueSignalsAndThePollGivesNull()
    {
        IgnoreUnlessWindows();
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var signal = new AutoResetEvent(false);
        using var queue = new EventQueue(sub);
        queue.SetReadySignal(signal);
        signal.WaitOne(0);

        sub.Close();

        Assert.Multiple(() =>
        {
            Assert.That(signal.WaitOne(Wait), Is.True);
            Assert.That(queue.Poll(TimeSpan.Zero, 0), Is.Null);
        });
    }

    [Test]
    public void AClearedSignalIsNotSignalledAndThePollStillGetsTheEvents()
    {
        IgnoreUnlessWindows();
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var signal = new AutoResetEvent(false);
        using var queue = new EventQueue(sub);
        queue.SetReadySignal(signal);
        sub.AddSymbols("A");
        queue.ClearReadySignal();
        signal.WaitOne(0);

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));

        Assert.Multiple(() =>
        {
            Assert.That(signal.WaitOne(Quiet), Is.False);
            Assert.That(queue.Poll(Wait, 0), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void ANewSignalReplacesTheOldOne()
    {
        IgnoreUnlessWindows();
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        using var first = new AutoResetEvent(false);
        using var second = new AutoResetEvent(false);
        using var queue = new EventQueue(sub);
        queue.SetReadySignal(first);
        queue.SetReadySignal(second);
        sub.AddSymbols("A");
        first.WaitOne(0);

        endpoint.GetPublisher().PublishEvents(Sales("A", 1));

        Assert.Multiple(() =>
        {
            Assert.That(second.WaitOne(Wait), Is.True);
            Assert.That(first.WaitOne(0), Is.False);
        });
    }

    [Test]
    public void AnEventDisposedWhileItIsTheSignalStaysUsableByTheQueue()
    {
        IgnoreUnlessWindows();
        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var signal = new AutoResetEvent(false);
        var raw = signal.SafeWaitHandle.DangerousGetHandle();

        // A second handle of the same event tells whether the raw handle still refers to it, even when Windows has
        // given the value of a closed handle to a new object.
        Assert.That(DuplicateHandle(Self, raw, Self, out var original, 0, false, DuplicateSameAccess), Is.True);
        try
        {
            var queue = new EventQueue(sub);
            bool openWhileSet;
            IReadOnlyList<IEventType>? events;
            try
            {
                queue.SetReadySignal(signal);
                sub.AddSymbols("A");

                signal.Dispose();
                endpoint.GetPublisher().PublishEvents(Sales("A", 1));
                events = queue.Poll(Wait, 0);
                openWhileSet = CompareObjectHandles(raw, original);
            }
            finally
            {
                queue.Dispose();
            }

            Assert.Multiple(() =>
            {
                Assert.That(events, Has.Count.EqualTo(1));
                Assert.That(openWhileSet, Is.True, "The queue keeps the handle of the event open");
                Assert.That(CompareObjectHandles(raw, original), Is.False, "The dispose releases the handle");
            });
        }
        finally
        {
            _ = CloseHandle(original);
        }
    }

    [Test]
    public void ADisposedEventIsRefused()
    {
        IgnoreUnlessWindows();
        using var queue = EventQueue.CreateShared();
        var signal = new AutoResetEvent(false);
        signal.Dispose();

        Assert.Throws<ObjectDisposedException>(() => queue.SetReadySignal(signal));
    }

    [Test]
    public void AnEventFdIsSignalledWhenEventsArrive()
    {
        if (!PlatformUtils.IsLinux)
        {
            // A non-blocking pipe on macOS needs fcntl, which is variadic: P/Invoke cannot call it on Apple arm64.
            Assert.Ignore("eventfd is a Linux descriptor.");
        }

        using var endpoint = DXEndpoint.Create(LocalHub);
        using var sub = endpoint.GetFeed().CreateSubscription(typeof(TimeAndSale));
        var fd = Libc.EventFd(0, Libc.EventFdNonBlock);
        Assert.That(fd, Is.GreaterThanOrEqualTo(0), "eventfd");
        try
        {
            using var queue = EventQueue.CreateShared();
            queue.Attach(sub, 9);
            queue.SetReadySignal(fd);
            sub.AddSymbols("A");

            endpoint.GetPublisher().PublishEvents(Sales("A", 1));
            var events = PollOnSignal(queue, () => WaitReadable(fd, Wait) && Drain(fd), 1);

            queue.ClearReadySignal();
            Drain(fd);
            endpoint.GetPublisher().PublishEvents(Sales("A", 2));
            var quietAfterClear = !WaitReadable(fd, Quiet);

            Assert.Multiple(() =>
            {
                Assert.That(events.Select(e => e.Tag), Is.EqualTo(new[] { 9L }));
                Assert.That(quietAfterClear, Is.True, "A cleared signal is not written");
            });
        }
        finally
        {
            _ = Libc.Close(fd);
        }
    }

    [Test]
    public void ABlockingOrReadOnlyDescriptorIsRefusedByTheLibrary()
    {
        if (PlatformUtils.IsWindows)
        {
            Assert.Ignore("File descriptors are ready signals on Linux and macOS.");
        }

        var fds = new int[2];
        Assert.That(Libc.Pipe(fds), Is.Zero, "pipe");
        var (read, write) = (fds[0], fds[1]);
        try
        {
            using var queue = EventQueue.CreateShared();
            Assert.Multiple(() =>
            {
                var blocking = Assert.Throws<JavaException>(() => queue.SetReadySignal(write));
                Assert.That(blocking!.JavaClassName, Is.EqualTo("java.lang.IllegalArgumentException"));
                var readOnly = Assert.Throws<JavaException>(() => queue.SetReadySignal(read));
                Assert.That(readOnly!.JavaClassName, Is.EqualTo("java.lang.IllegalArgumentException"));
            });
        }
        finally
        {
            _ = Libc.Close(read);
            _ = Libc.Close(write);
        }
    }

    [Test]
    public void TheObjectOfTheOtherPlatformIsRefusedBeforeTheNativeCall()
    {
        using var queue = EventQueue.CreateShared();
        using var signal = new AutoResetEvent(false);

        if (PlatformUtils.IsWindows)
        {
            Assert.Throws<PlatformNotSupportedException>(() => queue.SetReadySignal(1));
        }
        else
        {
            Assert.Throws<PlatformNotSupportedException>(() => queue.SetReadySignal(signal));
        }
    }

    [Test]
    public void InvalidArgumentsAreRefused()
    {
        var queue = EventQueue.CreateShared();
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => queue.SetReadySignal(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => queue.SetReadySignal(-1));
        });

        queue.Dispose();
        using var signal = new AutoResetEvent(false);
        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => queue.ClearReadySignal());
            Assert.Throws<ObjectDisposedException>(() => SetOwnPlatformSignal(queue, signal));
        });
    }

    [Test]
    public void AnOldLibraryOrAnotherRevisionGivesNotSupportedBeforeTheNativeCall()
    {
        var withoutSignal = new FeatureNative(name => name != FeatureNative.EventQueueReadySignal);
        var otherRevision = new FeatureNative(_ => true, () => FeatureNative.AdvancedRevision + 1);
        using var old = EventQueue.CreateShared(withoutSignal);
        using var other = EventQueue.CreateShared(otherRevision);
        using var signal = new AutoResetEvent(false);

        Assert.Multiple(() =>
        {
            var absent = Assert.Throws<NotSupportedException>(() => SetOwnPlatformSignal(old, signal));
            Assert.That(absent!.Message, Does.Contain(FeatureNative.EventQueueReadySignal).And.Contain("3.13.0"));
            Assert.Throws<NotSupportedException>(() => old.ClearReadySignal());
            var revision = Assert.Throws<NotSupportedException>(() => SetOwnPlatformSignal(other, signal));
            Assert.That(revision!.Message, Does.Contain("revision"));
        });
    }

    private static void IgnoreUnlessWindows()
    {
        if (!PlatformUtils.IsWindows)
        {
            Assert.Ignore("Wait handles are ready signals on Windows.");
        }
    }

    /// <summary>
    /// Sets a ready signal of the current platform: the event on Windows, the descriptor of the standard input
    /// elsewhere (the checks under test run before the native call).
    /// </summary>
    private static void SetOwnPlatformSignal(EventQueue queue, EventWaitHandle signal)
    {
        if (PlatformUtils.IsWindows)
        {
            queue.SetReadySignal(signal);
        }
        else
        {
            queue.SetReadySignal(0);
        }
    }

    /// <summary>
    /// Waits for the signal and polls with the timeout zero, as an event loop does, until the queue gives
    /// <paramref name="count"/> events; a signal without events is possible.
    /// </summary>
    private static List<TaggedEvent> PollOnSignal(EventQueue queue, Func<bool> waitForSignal, int count)
    {
        var events = new List<TaggedEvent>();
        while (events.Count < count)
        {
            Assert.That(waitForSignal(), Is.True, $"No signal after {events.Count} events");
            var more = queue.PollTagged(TimeSpan.Zero, 0);
            Assert.That(more, Is.Not.Null, "The queue is closed");
            events.AddRange(more!);
        }

        return events;
    }

    private static TimeAndSale[] Sales(string symbol, params int[] values) =>
        values.Select(v => new TimeAndSale(symbol) { Price = v, Size = v * 10, Sequence = v }).ToArray();

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool DuplicateHandle(
        IntPtr sourceProcess,
        IntPtr sourceHandle,
        IntPtr targetProcess,
        out IntPtr targetHandle,
        uint desiredAccess,
        bool inheritHandle,
        uint options);

    // Windows 10 and later.
    [DllImport("kernelbase")]
    private static extern bool CompareObjectHandles(IntPtr first, IntPtr second);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    private static bool WaitReadable(int fd, TimeSpan timeout)
    {
        var poll = new Libc.PollFd { Fd = fd, Events = Libc.PollIn };
        return Libc.Poll(ref poll, new UIntPtr(1), (int)timeout.TotalMilliseconds) > 0
               && (poll.Revents & Libc.PollIn) != 0;
    }

    /// <summary>
    /// Reads the eventfd once, which resets it; returns <c>true</c> for use in a condition.
    /// </summary>
    private static bool Drain(int fd)
    {
        var buffer = new byte[64];
        while (Libc.Read(fd, buffer, (IntPtr)buffer.Length).ToInt64() > 0)
        {
        }

        return true;
    }

    private static class Libc
    {
        public const int EventFdNonBlock = 0x800;
        public const short PollIn = 1;

        [DllImport("libc", EntryPoint = "pipe", SetLastError = true)]
        public static extern int Pipe(int[] fds);

        [DllImport("libc", EntryPoint = "eventfd", SetLastError = true)]
        public static extern int EventFd(uint initialValue, int flags);

        [DllImport("libc", EntryPoint = "poll", SetLastError = true)]
        public static extern int Poll(ref PollFd fds, UIntPtr count, int timeout);

        [DllImport("libc", EntryPoint = "read", SetLastError = true)]
        public static extern IntPtr Read(int fd, byte[] buffer, IntPtr count);

        [DllImport("libc", EntryPoint = "close", SetLastError = true)]
        public static extern int Close(int fd);

        [StructLayout(LayoutKind.Sequential)]
        public struct PollFd
        {
            public int Fd;
            public short Events;
            public short Revents;
        }
    }
}
