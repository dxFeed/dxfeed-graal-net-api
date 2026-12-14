// <copyright file="InstrumentProfileConnection.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Threading;
using DxFeed.Graal.Net.Native.Ipf;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Ipf.Live;

/// <summary>
/// Connects to an instrument profile URL and reads instrument profiles with support of
/// streaming live updates.
/// Please see <b>Instrument Profile Format</b> documentation for complete description.
/// <p/>The key different between this class and InstrumentProfileReader is that the later just reads
/// a snapshot of a set of instrument profiles, while this classes allows to track live updates, e.g.
/// addition and removal of instruments.
/// <p/>To use this class you need an address of the data source from you data provider. The name of the IPF file can
/// also serve as an address for debugging purposes.
/// <p/>The recommended usage of this class to receive a live stream of instrument profile updates is:
/// <code>
/// var collector = new InstrumentProfileCollector();
/// var connection = InstrumentProfileConnection.CreateConnection(address, collector);
/// connection.Start();
/// // Waits for the first full snapshot of the profiles.
/// connection.WaitUntilCompleted(TimeSpan.FromSeconds(10));
/// collector.AddUpdateListener(profiles => { /* process the profiles */ });
/// </code>
/// <p/>The address may carry a user and a password: an application must not log or print it.
/// </summary>
public class InstrumentProfileConnection
{
    private readonly InstrumentProfileConnectionHandle handle;
    private readonly InstrumentProfileCollector collector;
    private readonly object listenersLock = new();

    private readonly Dictionary<StateChangeListener, List<InstrumentProfileConnectionStateListenerHandle>>
        listeners = new();

    private bool listenersClosed;

    private InstrumentProfileConnection(string address, InstrumentProfileCollector collector)
    {
        handle = InstrumentProfileConnectionHandle.Create(address, collector.GetHandle());
        this.collector = collector;
    }

    /// <summary>
    /// Notifies a change in the state of an instrument profile connection.
    /// </summary>
    /// <param name="oldState">The old state of the connection.</param>
    /// <param name="newState">The new state of the connection.</param>
    public delegate void StateChangeListener(State oldState, State newState);

    /// <summary>
    /// A list of instrument profile connection states.
    /// </summary>
    public enum State
    {
        /// <summary>
        /// Instrument profile connection is not started yet.
        /// <see cref="Start"/> was not invoked yet.
        /// </summary>
        NotConnected,

        /// <summary>
        /// Connection is being established.
        /// </summary>
        Connecting,

        /// <summary>
        /// Connection was established.
        /// </summary>
        Connected,

        /// <summary>
        /// Initial instrument profiles snapshot was fully read (this state is set only once).
        /// </summary>
        Completed,

        /// <summary>
        /// Instrument profile connection was <see cref="Close"/>.
        /// </summary>
        Closed,
    }

    /// <summary>
    /// Creates instrument profile connection with a specified address and collector.
    /// Address may be just "&lt;host&gt;:&lt;port&gt;" of server, URL, or a file path.
    /// The "[update=&lt;period&gt;]" clause can be optionally added at the end of the address to
    /// specify an {@link #getUpdatePeriod() update period} via an address string.
    /// Default update period is 1 minute.
    /// </summary>
    /// <param name="address">The connection address.</param>
    /// <param name="collector">The instrument profile collector to push updates into.</param>
    /// <returns>New instrument profile connection.</returns>
    public static InstrumentProfileConnection CreateConnection(string address, InstrumentProfileCollector collector) =>
        new(address, collector);

    /// <summary>
    /// Returns the address of this instrument profile connection.
    /// It does not include additional options specified as part of the address.
    /// </summary>
    /// <returns>The address of this instrument profile connection.</returns>
    public string GetAddress() =>
        handle.GetAddress()!;

    /// <summary>
    /// Returns update period in milliseconds.
    /// It is period of an update check when the instrument profiles source does not support live updates
    /// and/or when connection is dropped.
    /// </summary>
    /// <returns>The update period in milliseconds.</returns>
    public long GetUpdatePeriod() =>
        handle.GetUpdatePeriod();

    /// <summary>
    /// Changes update period in milliseconds.
    /// </summary>
    /// <param name="updatePeriod">The update period in milliseconds.</param>
    public void SetUpdatePeriod(long updatePeriod) =>
        handle.SetUpdatePeriod(updatePeriod);

    /// <summary>
    /// Returns last modification time (in milliseconds) of instrument profiles or zero if it is unknown.
    /// Note, that while the time is represented in milliseconds, the actual granularity of time here is a second.
    /// </summary>
    /// <returns>Last modification time (in milliseconds) of instrument profiles or zero if it is unknown.</returns>
    public long GetLastModified() =>
        handle.GetLastModified();

    /// <summary>
    /// Returns the state of this instrument profile connection.
    /// </summary>
    /// <returns>The state of this instrument profile connection.</returns>
    public State GetState() =>
        EnumUtil.ValueOf(handle.GetState());

    /// <summary>
    /// Adds listener that is notified about changes in <see cref="GetState"/> property.
    /// Installed listener can be removed with <see cref="RemoveStateChangeListener"/> method.
    /// <br/>
    /// The listener is notified on the thread that changes the state, while the connection holds its lock: on the
    /// thread of the connection for the transitions up to <see cref="State.Completed"/>, and on the thread that calls
    /// <see cref="Close"/> for the transition to <see cref="State.Closed"/>. It must return quickly and must not wait
    /// for another thread that uses this connection. A listener added twice is notified twice, until it is removed
    /// twice. An exception thrown by the listener is caught and logged by its type and stack trace (see
    /// <see cref="Logging"/>); later changes still notify the listener.
    /// <br/>
    /// <see cref="Close"/> removes all the listeners after they are notified about the transition to
    /// <see cref="State.Closed"/>; a listener added after <see cref="Close"/> is ignored, since the state does not
    /// change anymore.
    /// </summary>
    /// <param name="listener">The listener to add.</param>
    /// <exception cref="ArgumentNullException">If the listener is <c>null</c>.</exception>
    public void AddStateChangeListener(StateChangeListener listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        // The native calls run under the lock, so the registry always matches the native listeners. They do not take
        // the lock of the connection that the notifications hold, so a listener may call this method.
        lock (listenersLock)
        {
            if (listenersClosed)
            {
                return;
            }

            var listenerHandle = InstrumentProfileConnectionStateListenerHandle.Create(listener);
            try
            {
                handle.AddStateChangeListener(listenerHandle);
            }
            catch (Exception)
            {
                listenerHandle.Dispose();
                throw;
            }

            if (!listeners.TryGetValue(listener, out var handles))
            {
                handles = new List<InstrumentProfileConnectionStateListenerHandle>();
                listeners.Add(listener, handles);
            }

            handles.Add(listenerHandle);
        }
    }

    /// <summary>
    /// Removes listener that is notified about changes in <see cref="GetState"/> property.
    /// It removes the listener that was installed with <see cref="AddStateChangeListener"/> method.
    /// <br/>
    /// A listener added several times loses one registration per call. A listener not added to this connection is
    /// ignored. When this method returns, the removed registration is not notified anymore, unless this method is
    /// called by the listener itself: its notification in progress then completes.
    /// </summary>
    /// <param name="listener">The listener to remove.</param>
    /// <exception cref="ArgumentNullException">If the listener is <c>null</c>.</exception>
    public void RemoveStateChangeListener(StateChangeListener listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        InstrumentProfileConnectionStateListenerHandle listenerHandle;
        lock (listenersLock)
        {
            if (!listeners.TryGetValue(listener, out var handles))
            {
                return;
            }

            listenerHandle = handles[0];
            handle.RemoveStateChangeListener(listenerHandle);
            handles.RemoveAt(0);
            if (handles.Count == 0)
            {
                listeners.Remove(listener);
            }
        }

        // Outside the lock: the release waits for the notifications of the listener in progress on other threads,
        // and such a notification may wait for the lock.
        listenerHandle.Dispose();
    }

    /// <summary>
    /// Synchronously waits for full first snapshot read with timeout.
    /// </summary>
    /// <param name="timeout">How long to wait: <see cref="TimeSpan.Zero"/> returns at once,
    /// <see cref="Timeout.InfiniteTimeSpan"/> waits until the snapshot is read or the connection is closed.
    /// A fraction of a millisecond is rounded up.</param>
    /// <returns>
    /// <c>true</c> if <see cref="State.Completed"/> state was reached; <c>false</c> if the waiting time elapsed
    /// before snapshot was fully read, or the connection was closed before.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="timeout"/> is negative and is not
    /// <see cref="Timeout.InfiniteTimeSpan"/>.</exception>
    public bool WaitUntilCompleted(TimeSpan timeout)
    {
        if (timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "The timeout must not be negative, except Timeout.InfiniteTimeSpan.");
        }

        var timeoutInMs = timeout == Timeout.InfiniteTimeSpan
            ? long.MaxValue
            : (long)Math.Ceiling(timeout.TotalMilliseconds);
        return handle.WaitUntilCompleted(timeoutInMs);
    }

    /// <summary>
    /// Starts this instrument profile connection.
    /// </summary>
    public void Start() =>
        handle.Start();

    /// <summary>
    /// Closes this instrument profile connection. The state change listeners are notified about the transition to
    /// <see cref="State.Closed"/> and then removed. Later calls of this method do nothing.
    /// </summary>
    public void Close()
    {
        // Outside the lock of the listeners: the close notifies the listeners under the lock of the connection, and
        // a listener notified by the thread of the connection may wait for the lock of the listeners.
        handle.Close();

        List<InstrumentProfileConnectionStateListenerHandle> closed;
        lock (listenersLock)
        {
            listenersClosed = true;
            closed = new List<InstrumentProfileConnectionStateListenerHandle>();
            foreach (var handles in listeners.Values)
            {
                closed.AddRange(handles);
            }

            listeners.Clear();
        }

        // The connection keeps its native listeners, but the released ones are not called anymore, and the state does
        // not change after the close.
        foreach (var listenerHandle in closed)
        {
            listenerHandle.Dispose();
        }
    }
}
