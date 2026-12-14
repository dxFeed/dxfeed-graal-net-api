// <copyright file="TxEventProcessor.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.Models;

internal class TxEventProcessor<TE>
    where TE : class, IIndexedEvent
{
    private readonly List<TE> _pendingEvents = new();
    private readonly ITransactionProcessor<TE> _transactionProcessor;
    private readonly ISnapshotProcessor<TE> _snapshotProcessor;
    private bool _isPartialSnapshot;
    private bool _isCompleteSnapshot;

    public TxEventProcessor(bool isBatchProcessing, bool isSnapshotProcessing, Listener<TE> listener)
    {
        _transactionProcessor = isBatchProcessing
            ? new BatchTransactionProcessor(listener)
            : new NotifyTransactionProcessor(listener);
        _snapshotProcessor = isSnapshotProcessing
            ? new ProcessingSnapshotProcessor(listener)
            : new NotifySnapshotProcessor(listener);
    }

    /// <summary>
    /// Receives a completed transaction or snapshot: a new list for each call, which the processor never changes.
    /// </summary>
    /// <typeparam name="TE">The type of the events.</typeparam>
    /// <param name="events">The events.</param>
    /// <param name="isSnapshot">Whether the events are a snapshot.</param>
    public delegate void Listener<in TE>(IEnumerable<TE> events, bool isSnapshot);

    private interface ITransactionProcessor<TE>
    {
        void ProcessTransaction(List<TE> events);

        void ProcessingBatch();
    }

    private interface ISnapshotProcessor<TE>
    {
        void ProcessSnapshot(List<TE> events);
    }

    /// <summary>
    /// Processes an event of the source of this processor. The state of the processor is updated before the listener
    /// is called, so an exception of the listener, which this method throws, leaves it consistent: the events of the
    /// completed transaction or snapshot are not delivered again.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>
    /// <c>true</c> if the event completes a transaction or a snapshot; then call <see cref="ReceiveAllEventsInBatch"/>
    /// at the end of the batch.
    /// </returns>
    public bool ProcessEvent(TE e)
    {
        if (EventFlags.IsSnapshotBegin(e))
        {
            _isPartialSnapshot = true;
            _isCompleteSnapshot = false;

            // Remove any unprocessed leftovers on new snapshot.
            _pendingEvents.Clear();
        }

        if (_isPartialSnapshot && EventFlags.IsSnapshotEndOrSnip(e))
        {
            _isPartialSnapshot = false;
            _isCompleteSnapshot = true;
        }

        // Defer processing of this event while snapshot in progress or tx pending.
        _pendingEvents.Add(e);
        if (EventFlags.IsPending(e) || _isPartialSnapshot)
        {
            // Waiting for the end of snapshot or transaction.
            return false;
        }

        // We have completed transaction or snapshot. Take the pending events and reset the state before the
        // listener is called, so that the state stays consistent if the listener throws.
        var events = new List<TE>(_pendingEvents);
        _pendingEvents.Clear();
        if (_isCompleteSnapshot)
        {
            // Completed snapshot.
            _isCompleteSnapshot = false;
            _snapshotProcessor.ProcessSnapshot(events);
        }
        else
        {
            // Completed transaction.
            _transactionProcessor.ProcessTransaction(events);
        }

        return true;
    }

    public void ReceiveAllEventsInBatch() =>
        _transactionProcessor.ProcessingBatch();

    private sealed class BatchTransactionProcessor : ITransactionProcessor<TE>
    {
        private readonly Listener<TE> _listener;
        private readonly List<TE> _transactions = new();

        public BatchTransactionProcessor(Listener<TE> listener) =>
            _listener = listener;

        public void ProcessTransaction(List<TE> events) =>
            _transactions.AddRange(events);

        public void ProcessingBatch()
        {
            if (_transactions.Count == 0)
            {
                return;
            }

            // Take the transactions before the listener is called, so that none comes back if it throws.
            var transactions = new List<TE>(_transactions);
            _transactions.Clear();
            _listener.Invoke(transactions, false);
        }
    }

    private sealed class NotifyTransactionProcessor : ITransactionProcessor<TE>
    {
        private readonly Listener<TE> _listener;

        public NotifyTransactionProcessor(Listener<TE> listener) =>
            _listener = listener;

        public void ProcessTransaction(List<TE> events) =>
            _listener.Invoke(events, false);

        public void ProcessingBatch()
        {
            // nothing to do
        }
    }

    private sealed class NotifySnapshotProcessor : ISnapshotProcessor<TE>
    {
        private readonly Listener<TE> _listener;

        public NotifySnapshotProcessor(Listener<TE> listener) =>
            _listener = listener;

        public void ProcessSnapshot(List<TE> events) =>
            _listener.Invoke(events, true);
    }

    private sealed class ProcessingSnapshotProcessor : ISnapshotProcessor<TE>
    {
        // Larger buffers are released after the snapshot, so that a model does not hold the memory of a deep book.
        private const int RetainedCapacity = 1024;

        private readonly Listener<TE> _listener;

        // The events of the snapshot in the order of their first arrival, a removed one left as null, and the position
        // of each index in it: the order of the OrderedDictionary that this replaces (a replaced event keeps its
        // place, a removed and added again one goes to the end), typed and without boxing of the indexes.
        private List<TE?> _events = new();
        private Dictionary<long, int> _positions = new();

        public ProcessingSnapshotProcessor(Listener<TE> listener) =>
            _listener = listener;

        public void ProcessSnapshot(List<TE> events)
        {
            foreach (var e in events)
            {
                if (IsRemove(e))
                {
                    if (_positions.TryGetValue(e.Index, out var removed))
                    {
                        _events[removed] = null;
                        _positions.Remove(e.Index);
                    }
                }
                else
                {
                    e.EventFlags = 0;
                    if (_positions.TryGetValue(e.Index, out var position))
                    {
                        _events[position] = e;
                    }
                    else
                    {
                        _positions.Add(e.Index, _events.Count);
                        _events.Add(e);
                    }
                }
            }

            // Take the snapshot before the listener is called, so that none of it comes back if it throws.
            var snapshot = new List<TE>(_positions.Count);
            foreach (var e in _events)
            {
                if (e != null)
                {
                    snapshot.Add(e);
                }
            }

            if (_events.Count > RetainedCapacity)
            {
                _events = new List<TE?>();
                _positions = new Dictionary<long, int>();
            }
            else
            {
                _events.Clear();
                _positions.Clear();
            }

            _listener.Invoke(snapshot, true);
        }

        private static bool IsRemove(TE e)
        {
            if ((e.EventFlags & EventFlags.RemoveEvent) != 0)
            {
                return true;
            }

            if (e is OrderBase order)
            {
                return !order.HasSize;
            }

            return false;
        }
    }
}
