// <copyright file="EventQueueHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Events;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.Subscription;

namespace DxFeed.Graal.Net.Native.Feed;

/// <summary>
/// A handle to an event queue, bound to one subscription or shared (<c>dxfg_v4_event_queue.h</c>).
/// The handle is released with <c>dxfg_v4_JavaObjectHandler_release</c>, which also closes the queue,
/// when it is disposed or collected. A call that takes the handle keeps it from being released until the call returns.
/// </summary>
internal sealed unsafe class EventQueueHandle : JavaHandle
{
    /// <summary>
    /// The result of <c>dxfg_v4_EventQueue_poll</c> with events (<c>DXFG_EXECUTE_SUCCESSFULLY</c>).
    /// </summary>
    private const int PollEvents = 0;

    /// <summary>
    /// The result of <c>dxfg_v4_EventQueue_poll</c> without events (<c>DXFG_EVENT_QUEUE_NO_EVENTS</c>); not an error.
    /// </summary>
    private const int PollNoEvents = 1;

    /// <summary>
    /// The result of <c>dxfg_v4_EventQueue_poll</c> on a closed queue (<c>DXFG_EVENT_QUEUE_CLOSED</c>); not an error.
    /// </summary>
    private const int PollClosed = 2;

    private EventQueueHandle(IntPtr handle)
        : base(handle)
    {
    }

    /// <summary>
    /// Creates a queue bound to the subscription (<c>dxfg_v4_EventQueue_new</c>).
    /// </summary>
    /// <param name="subscription">The subscription; it must have no executor and no queue.</param>
    /// <returns>The handle of the new queue.</returns>
    /// <exception cref="JavaException">
    /// With <c>java.lang.IllegalStateException</c> if the subscription has an executor or a queue, or is attached
    /// to a feed and has symbols.
    /// </exception>
    public static EventQueueHandle Create(SubscriptionHandle* subscription)
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.New(thread, subscription, out var queue));
        return new EventQueueHandle(queue);
    }

    /// <summary>
    /// Creates a shared queue with no subscription (<c>dxfg_v4_EventQueue_create</c>): the work posted to its
    /// executor (<see cref="GetExecutor"/>) runs inside the polls, on the polling thread.
    /// </summary>
    /// <returns>The handle of the new queue.</returns>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static EventQueueHandle CreateShared()
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.Create(thread, out var queue));
        return new EventQueueHandle(queue);
    }

    /// <summary>
    /// Attaches the subscription to the shared queue with the tag (<c>dxfg_v4_EventQueue_attach</c>).
    /// </summary>
    /// <param name="subscription">The subscription; it must have no executor and no queue.</param>
    /// <param name="tag">The tag of the events of the subscription in <see cref="PollTagged"/>.</param>
    /// <exception cref="JavaException">
    /// With <c>java.lang.IllegalStateException</c> if the queue is bound to a subscription, or if the subscription has
    /// an executor or a queue, or is attached to a feed and has symbols.
    /// </exception>
    public void Attach(SubscriptionHandle* subscription, long tag)
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.Attach(thread, this, subscription, tag));
    }

    /// <summary>
    /// Returns the executor of the shared queue (<c>dxfg_v4_EventQueue_getExecutor</c>). A handle of the executor
    /// keeps the queue open as a handle of the queue does.
    /// </summary>
    /// <returns>The handle of the executor.</returns>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public ExecutorHandle GetExecutor()
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.GetExecutor(thread, this, out var executor));
        return new ExecutorHandle(executor);
    }

    /// <summary>
    /// Makes the poll in progress, or the next poll, return at once (<c>dxfg_v4_EventQueue_wakeUp</c>).
    /// </summary>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public void WakeUp()
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.WakeUp(thread, this));
    }

    /// <summary>
    /// Returns the number of the events of the attached subscriptions that were lost
    /// (<c>dxfg_v4_EventQueue_getDroppedEvents</c>); it never decreases.
    /// </summary>
    /// <returns>The number of the dropped events.</returns>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public long GetDroppedEvents()
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.GetDroppedEvents(thread, this, out var droppedEvents));
        return droppedEvents;
    }

    /// <summary>
    /// Waits for the events of the queue and returns them (<c>dxfg_v4_EventQueue_poll</c>).
    /// </summary>
    /// <param name="timeoutMs">The time to wait in milliseconds: <c>0</c> returns at once, a negative value waits
    /// until events arrive or the queue is closed.</param>
    /// <param name="limit">The number of events after which no more are retrieved, <c>0</c> for no limit.</param>
    /// <returns>The events; an empty list if none arrived; <c>null</c> if the queue is closed.</returns>
    /// <exception cref="JavaException">If the poll failed.</exception>
    public IReadOnlyList<IEventType>? Poll(long timeoutMs, int limit)
    {
        var thread = GlossaryNative.CurrentThread;
        var status = Import.Poll(thread, this, timeoutMs, limit, out var list);
        GlossaryNative.Check(thread, status);
        return status switch
        {
            PollEvents => EventMapper.TakeList<IEventType>(thread, list),
            PollNoEvents => Array.Empty<IEventType>(),
            PollClosed => null,
            _ => throw new JavaException($"Unexpected result {status} of the poll of an event queue", null, null),
        };
    }

    /// <summary>
    /// Waits for the events of the queue and returns them with the tags of their subscriptions
    /// (<c>dxfg_v4_EventQueue_pollTagged</c>).
    /// </summary>
    /// <param name="timeoutMs">The time to wait in milliseconds, as in <see cref="Poll"/>.</param>
    /// <param name="limit">The number of events after which no more are retrieved, <c>0</c> for no limit.</param>
    /// <returns>The events with their tags; an empty list if none arrived; <c>null</c> if the queue is closed.
    /// </returns>
    /// <exception cref="JavaException">If the poll failed.</exception>
    public IReadOnlyList<TaggedEvent>? PollTagged(long timeoutMs, int limit)
    {
        var thread = GlossaryNative.CurrentThread;
        var status = Import.PollTagged(thread, this, timeoutMs, limit, out var list);
        GlossaryNative.Check(thread, status);
        return status switch
        {
            PollEvents => TakeTaggedList(thread, list),
            PollNoEvents => Array.Empty<TaggedEvent>(),
            PollClosed => null,
            _ => throw new JavaException($"Unexpected result {status} of the poll of an event queue", null, null),
        };
    }

    /// <summary>
    /// Sets, replaces or removes the ready signal of the queue (<c>dxfg_v4_EventQueue_setReadySignal</c>,
    /// experimental): the OS object that the library makes ready whenever the queue has work.
    /// </summary>
    /// <param name="kind">The kind of the object (<c>dxfg_v4_ready_signal_kind_t</c>): <c>0</c> removes the signal,
    /// <c>1</c> is a file descriptor, <c>2</c> is a Windows event.</param>
    /// <param name="handle">The file descriptor, or the <c>HANDLE</c> of the event; ignored for <c>0</c>.</param>
    /// <exception cref="JavaException">
    /// With <c>java.lang.IllegalArgumentException</c> if the kind is of the other OS or the object is invalid; the
    /// signal of the queue stays as it was then.
    /// </exception>
    public void SetReadySignal(int kind, long handle)
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.SetReadySignal(thread, this, kind, handle));
    }

    /// <summary>
    /// Closes the queue (<c>dxfg_v4_EventQueue_close</c>): the poll in progress returns the events it has or the
    /// closed state, and every later poll returns the closed state. It does not wait for the poll in progress.
    /// </summary>
    /// <exception cref="JavaException">If the close failed.</exception>
    public void CloseQueue()
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.Close(thread, this));
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        var thread = GlossaryNative.CurrentThread;
        ErrorCheck.SafeCallOnThread(thread, Import.Release(thread, handle));
    }

    /// <summary>
    /// Converts the events of the tagged list and releases the list, also when a conversion fails.
    /// </summary>
    private static List<TaggedEvent> TakeTaggedList(nint thread, TaggedEventListNative* list)
    {
        if (list == null)
        {
            return new List<TaggedEvent>();
        }

        try
        {
            var result = new List<TaggedEvent>(list->Size);
            for (var i = 0; i < list->Size; ++i)
            {
                result.Add(new TaggedEvent(EventMapper.FromNative(list->Elements[i]), list->Tags[i]));
            }

            return result;
        }
        finally
        {
            ErrorCheck.SafeCallOnThread(thread, Import.ReleaseTaggedList(thread, list));
        }
    }

    /// <summary>
    /// The list of events with a tag for each (<c>dxfg_v4_tagged_event_list</c>); its first two fields are those of
    /// <c>dxfg_v4_event_type_list</c>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct TaggedEventListNative
    {
        public int Size;
        public EventTypeNative** Elements;
        public long* Tags;
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_new")]
        public static extern int New(nint thread, SubscriptionHandle* subscription, out nint queue);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_create")]
        public static extern int Create(nint thread, out nint queue);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_attach")]
        public static extern int Attach(nint thread, EventQueueHandle queue, SubscriptionHandle* subscription, long tag);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_getExecutor")]
        public static extern int GetExecutor(nint thread, EventQueueHandle queue, out nint executor);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_wakeUp")]
        public static extern int WakeUp(nint thread, EventQueueHandle queue);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_getDroppedEvents")]
        public static extern int GetDroppedEvents(nint thread, EventQueueHandle queue, out long droppedEvents);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_poll")]
        public static extern int Poll(
            nint thread,
            EventQueueHandle queue,
            long timeoutInMilliseconds,
            int limit,
            out ListNative<EventTypeNative>* events);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_pollTagged")]
        public static extern int PollTagged(
            nint thread,
            EventQueueHandle queue,
            long timeoutInMilliseconds,
            int limit,
            out TaggedEventListNative* events);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_tagged_event_list_release")]
        public static extern int ReleaseTaggedList(nint thread, TaggedEventListNative* events);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_setReadySignal")]
        public static extern int SetReadySignal(nint thread, EventQueueHandle queue, int kind, long handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_EventQueue_close")]
        public static extern int Close(nint thread, EventQueueHandle queue);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }
}
