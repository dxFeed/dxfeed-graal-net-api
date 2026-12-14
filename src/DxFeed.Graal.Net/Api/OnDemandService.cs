// <copyright file="OnDemandService.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.ComponentModel;
using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.OnDemand;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Provides on-demand historical tick data replay controls.
/// This class is used to seamlessly transition from ordinary real-time or delayed data feed to the
/// replay of the tick-by-tick history of market data behaviour without any changes to the code
/// that consumes and process these market events.
/// <br/>
/// As soon as <see cref="Replay(DateTimeOffset, double)"/> method is invoked, the specified <see cref="DXEndpoint"/>
/// (of the <see cref="DXEndpoint.Role.Feed"/> or <see cref="DXEndpoint.Role.OnDemandFeed"/> role) is disconnected
/// from other data providers, pre-buffers historical tick data for replay, and starts replay of the data as if it was
/// coming from the data feeds now. All the usual APIs that are part of <see cref="DXFeed"/> like subscription, event
/// retrieval, and others work as usual during the replay.
/// <br/>
/// The on-demand historical tick data is provided by an address with the <c>(ondemand:&lt;address&gt;)</c>
/// component, for example <c>(ondemand:demo.dxfeed.com:7680)</c>, and needs credentials
/// (<see cref="DXEndpoint.User"/> and <see cref="DXEndpoint.Password"/>).
/// <see cref="IsReplaySupported"/> tells whether the endpoint is connected to such an address;
/// while it is not, <see cref="Replay(DateTimeOffset)"/> fails.
/// <br/>
/// Porting a Java class <c>com.dxfeed.ondemand.OnDemandService</c>.
/// For more details see <a href="https://docs.dxfeed.com/dxfeed/api/com/dxfeed/ondemand/OnDemandService.html">Javadoc</a>.
/// </summary>
/// <example>
/// <code>
/// var endpoint = DXEndpoint.Create(DXEndpoint.Role.OnDemandFeed);
/// endpoint.User(user).Password(password).Connect("(ondemand:demo.dxfeed.com:7680)");
/// var service = OnDemandService.GetInstance(endpoint);
/// service.Replay(new DateTimeOffset(2010, 5, 6, 14, 47, 48, TimeSpan.FromHours(-5)));
/// </code>
/// </example>
public sealed class OnDemandService : INotifyPropertyChanged
{
    private readonly OnDemandServiceHandle _handle;
    private readonly object _lock = new();
    private volatile PropertyChangedEventHandler? _handlers;
    private OnDemandPropertyChangeListenerHandle? _listener;
    private bool _closed;

    internal OnDemandService(DXEndpoint endpoint, OnDemandServiceHandle handle)
    {
        Endpoint = endpoint;
        _handle = handle;
    }

    /// <summary>
    /// Occurs when a property of this service changes, once per property: <see cref="IsReplaySupported"/>,
    /// <see cref="IsReplay"/>, <see cref="IsClear"/>, <see cref="Speed"/> or <see cref="Time"/>.
    /// The sender is this service; the event data is an <see cref="OnDemandPropertyChangedEventArgs"/> with the old
    /// and the new value.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The handlers are invoked on a thread of the executor of the <see cref="Endpoint"/>, not on the thread that
    /// changed the service, one change at a time. With an endpoint built with an <see cref="InPlaceExecutor"/>, they are
    /// invoked only when <see cref="InPlaceExecutor.ProcessAllPendingTasks"/> is called, on that thread.
    /// A UI application must pass the change to its UI thread itself.
    /// </para>
    /// <para>
    /// The event reports the changes the service reports. Not every change of a property is reported: for example,
    /// <see cref="StopAndClear"/> may change <see cref="IsClear"/> without a notification. Read the properties for the
    /// current state. While the replay runs, <see cref="Time"/> is reported as it advances, many times a second, so a
    /// handler must be quick.
    /// </para>
    /// <para>
    /// An exception thrown by a handler is written to the log (<see cref="Logging"/>) by its type and stack frames,
    /// never a message, and does not stop other handlers. A handler may add and remove handlers. No handler is invoked after the endpoint is
    /// closed. While the event has handlers, the endpoint references this service and its handlers.
    /// </para>
    /// </remarks>
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add => AddHandler(value);
        remove => RemoveHandler(value);
    }

    /// <summary>
    /// Gets the endpoint this service belongs to.
    /// </summary>
    public DXEndpoint Endpoint { get; }

    /// <summary>
    /// Gets a value indicating whether the on-demand historical data replay mode is supported.
    /// It is supported when the <see cref="Endpoint"/> is connected to an address with the
    /// <c>(ondemand:&lt;address&gt;)</c> component that specifies an on-demand historical data provider.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public bool IsReplaySupported =>
        _handle.IsReplaySupported();

    /// <summary>
    /// Gets a value indicating whether this service is in the replay mode.
    /// The replay mode is in effect after <see cref="Replay(DateTimeOffset)"/> and before
    /// <see cref="StopAndResume"/> or <see cref="StopAndClear"/>.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public bool IsReplay =>
        _handle.IsReplay();

    /// <summary>
    /// Gets a value indicating whether this service is in the clear mode.
    /// The clear mode is in effect after <see cref="StopAndClear"/> and before <see cref="StopAndResume"/> or
    /// <see cref="Replay(DateTimeOffset)"/>.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public bool IsClear =>
        _handle.IsClear();

    /// <summary>
    /// Gets the current or the last replay time: in the replay mode the time that is being replayed, otherwise the last
    /// time that was replayed. It is the Unix epoch if the replay was never started.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public DateTimeOffset Time =>
        TimeUtil.ToDateTimeOffset(_handle.GetTime());

    /// <summary>
    /// Gets the replay speed with respect to the real-time playback speed: 1 is the real-time speed.
    /// It is 0 when this service is not in the replay mode or the replay is paused.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public double Speed =>
        _handle.GetSpeed();

    /// <summary>
    /// Returns the on-demand service of the default application-wide <see cref="DXEndpoint.Role.OnDemandFeed"/>
    /// endpoint, the one <see cref="DXEndpoint.GetInstance(DXEndpoint.Role)"/> returns for that role.
    /// That endpoint is not connected to any other real-time or delayed data feed.
    /// Use <see cref="GetInstance(DXEndpoint)"/> to switch another feed to the replay and back.
    /// </summary>
    /// <returns>The on-demand service of the default <see cref="DXEndpoint.Role.OnDemandFeed"/> endpoint.</returns>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public static OnDemandService GetInstance() =>
        GetInstance(DXEndpoint.GetInstance(DXEndpoint.Role.OnDemandFeed));

    /// <summary>
    /// Returns the on-demand service of the specified endpoint. Each endpoint has one service, so the calls for the
    /// same endpoint return the same object.
    /// </summary>
    /// <param name="endpoint">
    /// The endpoint, of the <see cref="DXEndpoint.Role.Feed"/> or <see cref="DXEndpoint.Role.OnDemandFeed"/> role.
    /// </param>
    /// <returns>The on-demand service of the endpoint.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="endpoint"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If the endpoint has another role.</exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public static OnDemandService GetInstance(DXEndpoint endpoint)
    {
        if (endpoint == null)
        {
            throw new ArgumentNullException(nameof(endpoint));
        }

        var role = endpoint.GetRole();
        if (role != DXEndpoint.Role.Feed && role != DXEndpoint.Role.OnDemandFeed)
        {
            throw new ArgumentException(
                $"The on-demand service needs an endpoint with the role Feed or OnDemandFeed, not {role}.",
                nameof(endpoint));
        }

        return endpoint.GetOnDemandService();
    }

    /// <summary>
    /// Turns the replay mode on from the specified time with the real-time speed.
    /// This is the same as <see cref="Replay(DateTimeOffset, double)"/> with the speed 1.
    /// </summary>
    /// <param name="time">The time to start the replay from.</param>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// If the replay mode is not supported (<see cref="IsReplaySupported"/>) or the native call failed.
    /// </exception>
    public void Replay(DateTimeOffset time) =>
        Replay(time.ToUnixTimeMilliseconds());

    /// <summary>
    /// Turns the replay mode on from the specified time with the specified speed.
    /// The <see cref="Endpoint"/> is disconnected from other data providers, pre-buffers the historical tick data and
    /// replays it as if it came from the data feeds now. After the call <see cref="IsReplay"/> is <c>true</c>,
    /// <see cref="IsClear"/> is <c>false</c>, <see cref="Time"/> is the time that is being replayed and
    /// <see cref="Speed"/> is <paramref name="speed"/>.
    /// </summary>
    /// <param name="time">The time to start the replay from.</param>
    /// <param name="speed">
    /// The speed to start the replay with: 1 is the real-time speed, more than 1 is faster, less than 1 is slower
    /// and 0 is a pause.
    /// </param>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// If the replay mode is not supported (<see cref="IsReplaySupported"/>), the speed is negative or the native call
    /// failed.
    /// </exception>
    public void Replay(DateTimeOffset time, double speed) =>
        Replay(time.ToUnixTimeMilliseconds(), speed);

    /// <summary>
    /// Turns the replay mode on from the specified time with the real-time speed.
    /// This is the same as <see cref="Replay(long, double)"/> with the speed 1.
    /// </summary>
    /// <param name="timeMillis">The time to start the replay from, in milliseconds since the Unix epoch (UTC).</param>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// If the replay mode is not supported (<see cref="IsReplaySupported"/>) or the native call failed.
    /// </exception>
    public void Replay(long timeMillis) =>
        _handle.Replay(timeMillis);

    /// <summary>
    /// Turns the replay mode on from the specified time with the specified speed,
    /// as <see cref="Replay(DateTimeOffset, double)"/> does.
    /// </summary>
    /// <param name="timeMillis">The time to start the replay from, in milliseconds since the Unix epoch (UTC).</param>
    /// <param name="speed">
    /// The speed to start the replay with: 1 is the real-time speed, more than 1 is faster, less than 1 is slower
    /// and 0 is a pause.
    /// </param>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// If the replay mode is not supported (<see cref="IsReplaySupported"/>), the speed is negative or the native call
    /// failed.
    /// </exception>
    public void Replay(long timeMillis, double speed) =>
        _handle.Replay(timeMillis, speed);

    /// <summary>
    /// Pauses the replay and keeps the data snapshot: the current replay time is captured and the replay stops at it.
    /// This is the same as <see cref="SetSpeed"/> with the speed 0. Outside the replay mode it has no effect.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public void Pause() =>
        _handle.Pause();

    /// <summary>
    /// Stops the replay and resumes the ordinary data feed. It has no effect if the service is neither in the replay
    /// mode nor in the clear mode. After the call <see cref="IsReplay"/> and <see cref="IsClear"/> are <c>false</c>,
    /// <see cref="Time"/> is the last replayed time and <see cref="Speed"/> is 0.
    /// An <see cref="DXEndpoint.Role.OnDemandFeed"/> endpoint has no ordinary feed, so for it this works like
    /// <see cref="StopAndClear"/>.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public void StopAndResume() =>
        _handle.StopAndResume();

    /// <summary>
    /// Stops the incoming data and clears it without resuming the data updates, both in the replay mode and for the
    /// ordinary data feed. After the call <see cref="IsReplay"/> is <c>false</c>, <see cref="IsClear"/> is
    /// <c>true</c>, <see cref="Time"/> is the last replayed time and <see cref="Speed"/> is 0.
    /// The ordinary feed is resumed by <see cref="StopAndResume"/>, the replay is continued by
    /// <see cref="Replay(DateTimeOffset)"/>.
    /// </summary>
    /// <exception cref="Native.ErrorHandling.JavaException">If the native call failed.</exception>
    public void StopAndClear() =>
        _handle.StopAndClear();

    /// <summary>
    /// Changes the replay speed and continues the replay at the current time.
    /// </summary>
    /// <param name="speed">
    /// The new replay speed: 1 is the real-time speed, more than 1 is faster, less than 1 is slower and 0 is a pause.
    /// </param>
    /// <exception cref="Native.ErrorHandling.JavaException">
    /// If the speed is negative, if the service is not in the replay mode and the speed is not 0, or if the native call
    /// failed.
    /// </exception>
    public void SetSpeed(double speed) =>
        _handle.SetSpeed(speed);

    /// <summary>
    /// Stops the notifications and releases the native listener. Called when the endpoint is closed;
    /// no handler is invoked after it returns, except on the thread of a notification in progress that closes the
    /// endpoint.
    /// It never throws, so that the endpoint is closed: a failure of the native release is written to the standard
    /// error output (its type and stack frames, never a message).
    /// </summary>
    internal void Close()
    {
        OnDemandPropertyChangeListenerHandle? listener;
        lock (_lock)
        {
            _closed = true;
            _handlers = null;
            listener = DetachListener();
        }

        try
        {
            Release(listener);
        }
        catch (Exception e)
        {
            LoginErrors.Write("Failed to release the on-demand service property change listener", e);
        }
    }

    private void AddHandler(PropertyChangedEventHandler? handler)
    {
        if (handler == null)
        {
            return;
        }

        lock (_lock)
        {
            if (_closed)
            {
                return;
            }

            if (_listener == null)
            {
                var listener = OnDemandPropertyChangeListenerHandle.Create(OnPropertyChange);
                try
                {
                    _handle.AddPropertyChangeListener(listener);
                }
                catch (Exception)
                {
                    listener.ReleaseAndFree();
                    throw;
                }

                _listener = listener;
            }

            _handlers += handler;
        }
    }

    private void RemoveHandler(PropertyChangedEventHandler? handler)
    {
        if (handler == null)
        {
            return;
        }

        OnDemandPropertyChangeListenerHandle? listener = null;
        lock (_lock)
        {
            _handlers -= handler;
            if (_handlers == null)
            {
                listener = DetachListener();
            }
        }

        // The native release waits for a notification in progress, whose handler may add or remove a handler,
        // so it runs outside the lock.
        Release(listener);
    }

    /// <summary>
    /// Takes the attached listener and stops its notifications. Called under the lock;
    /// the caller then passes the listener to <see cref="Release"/> outside the lock.
    /// </summary>
    /// <returns>The listener, or <c>null</c> if none is attached.</returns>
    private OnDemandPropertyChangeListenerHandle? DetachListener()
    {
        var listener = _listener;
        _listener = null;
        listener?.Deactivate();
        return listener;
    }

    private void Release(OnDemandPropertyChangeListenerHandle? listener)
    {
        if (listener == null)
        {
            return;
        }

        try
        {
            _handle.RemovePropertyChangeListener(listener);
        }
        finally
        {
            listener.ReleaseAndFree();
        }
    }

    private void OnPropertyChange(string? propertyName, object? oldValue, object? newValue)
    {
        var handlers = _handlers;
        if (handlers == null)
        {
            return;
        }

        var args = new OnDemandPropertyChangedEventArgs(propertyName, oldValue, newValue);
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((PropertyChangedEventHandler)handler)(this, args);
            }
            catch (Exception e)
            {
                OnDemandPropertyChangeListenerHandle.ReportHandlerException(e);
            }
        }
    }
}
