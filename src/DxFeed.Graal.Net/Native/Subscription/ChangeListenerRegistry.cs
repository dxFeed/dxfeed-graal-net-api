// <copyright file="ChangeListenerRegistry.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Threading;
using DxFeed.Graal.Net.Api.Osub;

namespace DxFeed.Graal.Net.Native.Subscription;

/// <summary>
/// The lifecycle of the native change listeners of an observable subscription, shared by the feed and the publisher
/// subscriptions: one native listener per added handler, its addition and removal around the native call, the gate
/// of the callbacks, the wait for the callbacks in progress on close, and the release of the listeners outside the
/// callbacks.
/// </summary>
/// <remarks>
/// <para>
/// The registry works under the state lock of its owner, so the owner's checks of its own state (the closed flag, the
/// users of the native subscription) and the records of the listeners change together. The lock is never held across
/// a native call: the SDK calls the change listeners under its own lock of the subscription. The owner may call the
/// registry while it holds the lock, except <see cref="Add"/>, <see cref="Remove"/> and
/// <see cref="FinishClose"/>, which make native calls or wait.
/// </para>
/// <para>
/// A thread inside a callback of <b>any</b> subscription, feed or publisher, neither waits for callbacks on other
/// threads nor releases a listener inline, so a close from a callback cannot deadlock.
/// </para>
/// </remarks>
internal sealed class ChangeListenerRegistry
{
    /// <summary>
    /// The number of callbacks (event listeners and change handlers) of all subscriptions on the current thread.
    /// A thread inside a callback neither waits for other callbacks nor releases a native listener.
    /// </summary>
    [ThreadStatic]
    private static int _callbackDepthOfThread;

    private readonly object _stateLock;
    private readonly object _sender;
    private readonly Func<bool> _isClosed;
    private readonly Func<ChangeListenerKind?, bool> _isCallbackAllowed;
    private readonly Func<bool> _tryEnterOpenNative;
    private readonly Action _exitNative;
    private readonly Action<ChangeListenerHandle> _addNative;
    private readonly Action<ChangeListenerHandle> _removeNative;

    /// <summary>
    /// The native change listeners of the handlers, in the order they were added. Guarded by the state lock.
    /// </summary>
    private readonly List<ChangeListenerHandle> _changeListeners = new();

    /// <summary>
    /// The change listeners whose native addition is in progress. Their release belongs to <see cref="Add"/>: the
    /// native call still uses them, so <see cref="Remove"/> and <see cref="DetachAll"/> only take them out of
    /// <see cref="_changeListeners"/>. Guarded by the state lock.
    /// </summary>
    private readonly List<ChangeListenerHandle> _addingChangeListeners = new();

    /// <summary>
    /// The number of callbacks of the owner in progress. Guarded by the state lock.
    /// </summary>
    private int _callbacksInFlight;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeListenerRegistry"/> class.
    /// </summary>
    /// <param name="stateLock">The state lock of the owner.</param>
    /// <param name="sender">The sender passed to the handlers: the owner.</param>
    /// <param name="isClosed">
    /// Whether the owner is closed, so that nothing can be added. Called under the state lock.
    /// </param>
    /// <param name="isCallbackAllowed">
    /// Whether a callback may start: the kind of the change event, or <c>null</c> for an event listener of the owner.
    /// Called under the state lock.
    /// </param>
    /// <param name="tryEnterOpenNative">
    /// Starts a call that uses the native subscription of the open owner; <c>false</c> if the owner is closed or
    /// the native subscription is released. Called without the state lock.
    /// </param>
    /// <param name="exitNative">Ends a call started by <paramref name="tryEnterOpenNative"/>.</param>
    /// <param name="addNative">Adds a listener to the native subscription.</param>
    /// <param name="removeNative">Removes a listener from the native subscription.</param>
    public ChangeListenerRegistry(
        object stateLock,
        object sender,
        Func<bool> isClosed,
        Func<ChangeListenerKind?, bool> isCallbackAllowed,
        Func<bool> tryEnterOpenNative,
        Action exitNative,
        Action<ChangeListenerHandle> addNative,
        Action<ChangeListenerHandle> removeNative)
    {
        _stateLock = stateLock;
        _sender = sender;
        _isClosed = isClosed;
        _isCallbackAllowed = isCallbackAllowed;
        _tryEnterOpenNative = tryEnterOpenNative;
        _exitNative = exitNative;
        _addNative = addNative;
        _removeNative = removeNative;
    }

    /// <summary>
    /// Adds a handler of a change event: creates its native listener, records it and adds it to the subscription.
    /// The listener is recorded before the native call, because the SDK notifies it of the existing symbols during
    /// that call and the handler may remove itself there. Does nothing on a closed owner.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler; <c>null</c> is ignored.</param>
    public void Add(ChangeListenerKind kind, Delegate? handler)
    {
        if (handler == null || !_tryEnterOpenNative())
        {
            return;
        }

        try
        {
            var listener = ChangeListenerHandle.Create(kind, handler, CreateNotify(kind, handler));
            lock (_stateLock)
            {
                if (_isClosed())
                {
                    listener.Deactivate();
                    listener.ReleaseAndFree();
                    return;
                }

                _changeListeners.Add(listener);
                _addingChangeListeners.Add(listener);
            }

            var added = false;
            try
            {
                _addNative(listener);
                added = true;
            }
            finally
            {
                bool recorded;
                bool closed;
                lock (_stateLock)
                {
                    RemoveSame(_addingChangeListeners, listener);
                    if (added)
                    {
                        recorded = ContainsSame(_changeListeners, listener);
                    }
                    else
                    {
                        RemoveSame(_changeListeners, listener);
                        recorded = false;
                    }

                    closed = _isClosed();
                }

                // Otherwise the add failed, or Remove or DetachAll took the listener during the native call and left
                // its release here.
                if (!recorded)
                {
                    RemoveAndReleaseAfterAdd(listener, added && !closed);
                }
            }
        }
        finally
        {
            _exitNative();
        }
    }

    /// <summary>
    /// Removes the most recently added listener of the handler of a change event. The listener is deactivated before
    /// its native removal, so the <c>subscriptionClosed</c> notification of the removal does not reach the handler.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler; <c>null</c> is ignored.</param>
    public void Remove(ChangeListenerKind kind, Delegate? handler)
    {
        if (handler == null)
        {
            return;
        }

        ChangeListenerHandle? listener = null;
        var adding = false;
        lock (_stateLock)
        {
            for (var i = _changeListeners.Count - 1; i >= 0; --i)
            {
                var candidate = _changeListeners[i];
                if (candidate.Kind == kind && candidate.Handler.Equals(handler))
                {
                    listener = candidate;
                    _changeListeners.RemoveAt(i);
                    adding = ContainsSame(_addingChangeListeners, candidate);
                    break;
                }
            }
        }

        if (listener == null)
        {
            return;
        }

        listener.Deactivate();

        // The native addition is in progress (a handler that removes itself during the replay of the existing
        // symbols): Add removes and releases the listener after it.
        if (adding)
        {
            return;
        }

        var useNative = _tryEnterOpenNative();
        try
        {
            if (useNative)
            {
                _removeNative(listener);
            }
        }
        finally
        {
            if (useNative)
            {
                _exitNative();
            }

            ReleaseOutsideCallbacks(new List<ChangeListenerHandle> { listener });
        }
    }

    /// <summary>
    /// Starts a callback of a change handler or an event listener of the owner.
    /// </summary>
    /// <param name="kind">The kind of the change event, or <c>null</c> for an event listener.</param>
    /// <returns>
    /// <c>false</c> if the callback must be dropped, as the owner decides; then do not call
    /// <see cref="ExitCallback"/>.
    /// </returns>
    public bool TryEnterCallback(ChangeListenerKind? kind)
    {
        lock (_stateLock)
        {
            if (!_isCallbackAllowed(kind))
            {
                return false;
            }

            ++_callbacksInFlight;
        }

        ++_callbackDepthOfThread;
        return true;
    }

    /// <summary>
    /// Ends a callback started by <see cref="TryEnterCallback"/>.
    /// </summary>
    public void ExitCallback()
    {
        --_callbackDepthOfThread;
        lock (_stateLock)
        {
            if (--_callbacksInFlight == 0)
            {
                Monitor.PulseAll(_stateLock);
            }
        }
    }

    /// <summary>
    /// Takes every listener out of the registry, the first step of the close of the owner. Called after the owner
    /// is marked closed, so nothing is added meanwhile; may be called under the state lock.
    /// </summary>
    /// <returns>The listeners, for <see cref="FinishClose"/>.</returns>
    public DetachedListeners DetachAll()
    {
        lock (_stateLock)
        {
            var all = new List<ChangeListenerHandle>(_changeListeners);
            _changeListeners.Clear();

            // Add releases the listeners whose native addition is in progress.
            var releasable = all.FindAll(l => !ContainsSame(_addingChangeListeners, l));
            return new DetachedListeners(all, releasable);
        }
    }

    /// <summary>
    /// Ends the close of the owner: deactivates the listeners taken by <see cref="DetachAll"/>, waits for the
    /// callbacks in progress on other threads unless the current thread is inside a callback, and releases the
    /// listeners outside the callbacks. Must be called without the state lock.
    /// </summary>
    /// <param name="detached">The listeners taken by <see cref="DetachAll"/>.</param>
    public void FinishClose(DetachedListeners detached)
    {
        foreach (var listener in detached.All)
        {
            listener.Deactivate();
        }

        WaitForCallbacksOnOtherThreads();
        ReleaseOutsideCallbacks(detached.Releasable);
    }

    /// <summary>
    /// Releases the native change listeners. On a thread inside a callback, it passes them to the thread pool, so that
    /// a listener is never released inside its own callback and the thread does not wait for other callbacks.
    /// </summary>
    /// <param name="changeListeners">The listeners, taken out of the registry and deactivated.</param>
    private static void ReleaseOutsideCallbacks(List<ChangeListenerHandle> changeListeners)
    {
        if (changeListeners.Count == 0)
        {
            return;
        }

        if (_callbackDepthOfThread == 0)
        {
            Release(changeListeners);
            return;
        }

        ThreadPool.QueueUserWorkItem(_ => Release(changeListeners));
    }

    /// <summary>
    /// Releases the native change listeners. Must be called without the state lock.
    /// </summary>
    /// <param name="changeListeners">The listeners.</param>
    private static void Release(List<ChangeListenerHandle> changeListeners)
    {
        foreach (var listener in changeListeners)
        {
            try
            {
                listener.ReleaseAndFree();
            }
            catch (Exception e)
            {
                // ToDo Add log entry.
                Console.Error.WriteLine($"Exception when a subscription change listener is released: {e}");
            }
        }
    }

    /// <summary>
    /// Returns whether the list holds this very listener. <see cref="ChangeListenerHandle"/> compares by a native
    /// call, so lists of listeners are searched by reference.
    /// </summary>
    /// <param name="listeners">The list.</param>
    /// <param name="listener">The listener.</param>
    /// <returns><c>true</c> if the list holds the listener.</returns>
    private static bool ContainsSame(List<ChangeListenerHandle> listeners, ChangeListenerHandle listener) =>
        listeners.Exists(l => ReferenceEquals(l, listener));

    /// <summary>
    /// Removes this very listener from the list.
    /// </summary>
    /// <param name="listeners">The list.</param>
    /// <param name="listener">The listener.</param>
    /// <returns><c>true</c> if the list held the listener.</returns>
    private static bool RemoveSame(List<ChangeListenerHandle> listeners, ChangeListenerHandle listener)
    {
        var index = listeners.FindIndex(l => ReferenceEquals(l, listener));
        if (index < 0)
        {
            return false;
        }

        listeners.RemoveAt(index);
        return true;
    }

    /// <summary>
    /// Waits for the callbacks of the owner in progress, unless the current thread is inside a callback.
    /// Called after the owner is marked closed, so no callback starts meanwhile.
    /// </summary>
    private void WaitForCallbacksOnOtherThreads()
    {
        if (_callbackDepthOfThread != 0)
        {
            return;
        }

        lock (_stateLock)
        {
            while (_callbacksInFlight > 0)
            {
                Monitor.Wait(_stateLock);
            }
        }
    }

    /// <summary>
    /// Releases a listener that <see cref="Remove"/> or <see cref="DetachAll"/> took out during its native addition,
    /// or whose addition failed.
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <param name="removeNatively">
    /// Whether to remove it from the open subscription first: <see cref="Remove"/> took it before the SDK had it.
    /// Its <c>subscriptionClosed</c> notification is dropped.
    /// </param>
    private void RemoveAndReleaseAfterAdd(ChangeListenerHandle listener, bool removeNatively)
    {
        listener.Deactivate();
        try
        {
            if (removeNatively)
            {
                _removeNative(listener);
            }
        }
        finally
        {
            ReleaseOutsideCallbacks(new List<ChangeListenerHandle> { listener });
        }
    }

    /// <summary>
    /// Creates the function that a native change listener calls to invoke the handler with the owner as the sender.
    /// </summary>
    /// <param name="kind">The kind of the event.</param>
    /// <param name="handler">The handler of the event.</param>
    /// <returns>The function.</returns>
    private Action<ISet<object>?> CreateNotify(ChangeListenerKind kind, Delegate handler)
    {
        Action<ISet<object>?> invoke;
        switch (kind)
        {
            case ChangeListenerKind.SymbolsAdded:
            case ChangeListenerKind.SymbolsRemoved:
                var symbolsHandler = (EventHandler<SymbolsChangedEventArgs>)handler;
                invoke = symbols => symbolsHandler(
                    _sender,
                    new SymbolsChangedEventArgs(symbols ?? (IEnumerable<object>)Array.Empty<object>()));
                break;
            default:
                var eventHandler = (EventHandler)handler;
                invoke = _ => eventHandler(_sender, EventArgs.Empty);
                break;
        }

        return symbols =>
        {
            if (!TryEnterCallback(kind))
            {
                return;
            }

            try
            {
                invoke(symbols);
            }
            finally
            {
                ExitCallback();
            }
        };
    }

    /// <summary>
    /// The listeners that <see cref="DetachAll"/> took out of the registry.
    /// </summary>
    internal readonly struct DetachedListeners
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DetachedListeners"/> struct.
        /// </summary>
        /// <param name="all">All the listeners.</param>
        /// <param name="releasable">The listeners that <see cref="FinishClose"/> releases.</param>
        public DetachedListeners(List<ChangeListenerHandle> all, List<ChangeListenerHandle> releasable)
        {
            All = all;
            Releasable = releasable;
        }

        /// <summary>
        /// Gets all the listeners: each is deactivated.
        /// </summary>
        public List<ChangeListenerHandle> All { get; }

        /// <summary>
        /// Gets the listeners whose native addition is not in progress: <see cref="FinishClose"/> releases them, and
        /// <see cref="Add"/> releases the others.
        /// </summary>
        public List<ChangeListenerHandle> Releasable { get; }
    }
}
