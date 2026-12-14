// <copyright file="DXEndpointWrapper.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Native.Executors;
using DxFeed.Graal.Net.Native.Feed;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Native.OnDemand;
using DxFeed.Graal.Net.Native.Publisher;
using static DxFeed.Graal.Net.Api.DXEndpoint;

namespace DxFeed.Graal.Net.Native.Endpoint;

internal sealed unsafe class DXEndpointWrapper : IDisposable
{
    private readonly DXEndpointHandle endpoint;
    private readonly Lazy<FeedNative> feed;
    private readonly Lazy<DXPublisherHandle> publisher;
    private readonly HandleMap<StateChangeListener, StateChangeListenerHandle> listeners;
    private readonly object _connectorListenerLock = new();
    private MessageConnectorListenerHandle? _connectorListener;
    private bool _closed;
    private InPlaceExecutor? _executor;

    private DXEndpointWrapper(DXEndpointHandle endpoint, InPlaceExecutor? executor)
    {
        this.endpoint = endpoint;
        _executor = executor;
        feed = new(() => new FeedNative(endpoint.GetFeed()));
        publisher = new(endpoint.GetPublisher);
        listeners = new(StateChangeListenerHandle.Create);
    }

    public void Close() =>
        CloseEndpoint(endpoint.Close);

    public void CloseAndAwaitTermination() =>
        CloseEndpoint(endpoint.CloseAndAwaitTermination);

    public void User(string user) =>
        endpoint.SetUser(user);

    public void Password(string password) =>
        endpoint.SetPassword(password);

    public void Connect(string address) =>
        endpoint.Connect(address);

    public void Reconnect() =>
        endpoint.Reconnect();

    public void Disconnect() =>
        endpoint.Disconnect();

    public void DisconnectAndClear() =>
        endpoint.DisconnectAndClear();

    public void AwaitProcessed() =>
        endpoint.AwaitProcessed();

    public void AwaitNotConnected() =>
        endpoint.AwaitNotConnected();

    public int GetState() =>
        endpoint.GetState();

    public void AddStateChangeListener(StateChangeListener listener)
    {
        // The handle is in the map before the native addition, so that a concurrent removal finds it.
        var handle = listeners.Add(listener);
        try
        {
            endpoint.AddStateChangeListener(handle);
        }
        catch (Exception)
        {
            if (listeners.Remove(listener, handle))
            {
                handle.Dispose();
            }

            throw;
        }
    }

    public void RemoveStateChangeListener(StateChangeListener listener)
    {
        if (listeners.TryRemove(listener, out var handle))
        {
            using (handle)
            {
                endpoint.RemoveStateChangeListener(handle);
            }
        }
    }

    public List<MessageConnectorInfo> GetConnectors(bool withIoStatistics, bool withLastError) =>
        MessageConnectorNative.GetConnectors(GlossaryNative.CurrentThread, endpoint, withIoStatistics, withLastError);

    public ConnectionError? GetLastConnectionError() =>
        MessageConnectorNative.GetLastConnectionError(GlossaryNative.CurrentThread, endpoint);

    public long GetRequestedAggregationPeriodMillis() =>
        endpoint.GetRequestedAggregationPeriodMillis();

    public void SetRequestedAggregationPeriodMillis(long period) =>
        endpoint.SetRequestedAggregationPeriodMillis(period);

    public TimePeriodInfo GetAggregationPeriodInfo() =>
        endpoint.GetAggregationPeriodInfo();

    /// <summary>
    /// Adds a message connector listener. The first addition creates the native listener and adds it to the endpoint;
    /// after the endpoint is closed an addition does nothing.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <param name="read">
    /// The function that reads the snapshot in a call; it is used only when the native listener is created.
    /// </param>
    public void AddMessageConnectorListener(
        MessageConnectorListener listener,
        Func<nint, nint, MessageConnectorInfo> read)
    {
        lock (_connectorListenerLock)
        {
            if (_closed)
            {
                return;
            }

            if (_connectorListener == null)
            {
                var handle = MessageConnectorListenerHandle.Create(read);
                try
                {
                    handle.AddTo(endpoint);
                }
                catch (Exception)
                {
                    handle.ReleaseAndFree();
                    throw;
                }

                _connectorListener = handle;
            }

            _connectorListener.Add(listener);
        }
    }

    /// <summary>
    /// Removes one addition of a message connector listener. It does not wait for a call in progress:
    /// the native listener stays added until the endpoint is closed.
    /// </summary>
    /// <param name="listener">The listener.</param>
    public void RemoveMessageConnectorListener(MessageConnectorListener listener)
    {
        lock (_connectorListenerLock)
        {
            _connectorListener?.Remove(listener);
        }
    }

    public FeedNative GetFeed() =>
        feed.Value;

    public DXPublisherHandle GetPublisher() =>
        publisher.Value;

    public OnDemandServiceHandle GetOnDemandService() =>
        OnDemandServiceHandle.GetInstance(endpoint);

    public void Executor(InPlaceExecutor executor)
    {
        _executor = executor;
        endpoint.Executor(executor);
    }

    public void Dispose() =>
        Close();

    /// <summary>
    /// Closes the endpoint for each of the close paths. The message connector listener is deactivated under the lock,
    /// then removed and released outside it, after the endpoint is closed: the release waits for a call in progress,
    /// which may itself take the lock to add a listener.
    /// </summary>
    /// <param name="close">The native close.</param>
    private void CloseEndpoint(Action close)
    {
        MessageConnectorListenerHandle? connectorListener;
        lock (_connectorListenerLock)
        {
            _closed = true;
            connectorListener = _connectorListener;
            _connectorListener = null;
            connectorListener?.Deactivate();
        }

        try
        {
            close();
        }
        finally
        {
            if (connectorListener != null)
            {
                try
                {
                    connectorListener.RemoveFrom(endpoint);
                }
                finally
                {
                    connectorListener.ReleaseAndFree();
                }
            }
        }
    }

    public sealed class BuilderWrapper : IDisposable
    {
        private readonly BuilderHandle builder = BuilderHandle.Create();
        private InPlaceExecutor? _executor;

        public void WithRole(Role role) =>
            builder.WithRole(role);

        public void WithExecutor(InPlaceExecutor executor)
        {
            _executor = executor;
            builder.WithExecutor(executor);
        }

        public void WithProperty(string key, string value) =>
            builder.WithProperty(key, value);

        public bool SupportsProperty(string key) =>
            builder.SupportsProperty(key);

        public DXEndpointWrapper Build() =>
            new(builder.Build(), _executor);

        public void Dispose() =>
            builder.Dispose();
    }
}
