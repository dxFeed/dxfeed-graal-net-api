// <copyright file="IndexedEventList.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// The events of one source of an <see cref="AbstractIndexedEventModel{TE}"/>, ordered by the
/// <see cref="IIndexedEvent.Index"/>, one event for each index: two parallel arrays, the indexes and the events.
///
/// <para>A single event is found by a binary search and inserted or removed by a shift of the arrays, as a
/// <see cref="SortedList{TKey,TValue}"/> does. A batch of many events, a snapshot or a transaction, is sorted once and
/// merged with the list in one pass, so a snapshot of n events in any order of indexes costs O(n log n), not the
/// O(n²) of n inserts at the front; the first events are dropped by one shift.</para>
///
/// <para>The class is not thread-safe; the model calls it under its lock.</para>
/// </summary>
/// <typeparam name="TE">The type of the events.</typeparam>
internal sealed class IndexedEventList<TE>
    where TE : class, IIndexedEvent
{
    /// <summary>
    /// The smallest batch that is sorted and merged; a smaller one is applied event by event.
    /// </summary>
    internal const int MergeThreshold = 16;

    private long[] _indexes = Array.Empty<long>();
    private TE[] _events = Array.Empty<TE>();
    private int _count;

    /// <summary>
    /// Gets the number of events.
    /// </summary>
    public int Count =>
        _count;

    /// <summary>
    /// Applies the events in their order, with the same result as one call of <see cref="Apply(TE)"/> for each:
    /// an event with <see cref="EventFlags.RemoveEvent"/> removes the event with its index, any other event is stored,
    /// with its flags cleared, in place of the event with its index. When <paramref name="replace"/> is <c>true</c>,
    /// the events replace all events of the list, as a complete snapshot does.
    /// </summary>
    /// <param name="events">The events, in the order of arrival.</param>
    /// <param name="replace"><c>true</c> to clear the list first.</param>
    /// <returns><c>true</c> when the list changed.</returns>
    public bool ApplyAll(List<TE> events, bool replace)
    {
        var changed = false;
        if (replace)
        {
            changed = _count > 0;
            if (events.Count < MergeThreshold)
            {
                Clear();
            }
        }

        if (events.Count < MergeThreshold)
        {
            foreach (var e in events)
            {
                changed |= Apply(e);
            }

            return changed;
        }

        return Merge(events, replace) | changed;
    }

    /// <summary>
    /// Applies one event: an event with <see cref="EventFlags.RemoveEvent"/> removes the event with its index (a
    /// removal of a missing event changes nothing), any other event is stored, with its flags cleared, in place of
    /// the event with its index.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns><c>true</c> when the list changed.</returns>
    public bool Apply(TE e)
    {
        var position = Array.BinarySearch(_indexes, 0, _count, e.Index);
        if (IsRemove(e))
        {
            if (position < 0)
            {
                return false;
            }

            _count--;
            Array.Copy(_indexes, position + 1, _indexes, position, _count - position);
            Array.Copy(_events, position + 1, _events, position, _count - position);
            _events[_count] = null!;
            return true;
        }

        e.EventFlags = 0; // the stored events have no flags
        if (position >= 0)
        {
            _events[position] = e;
            return true;
        }

        position = ~position;
        if (_count == _indexes.Length)
        {
            Grow(_count + 1);
        }

        Array.Copy(_indexes, position, _indexes, position + 1, _count - position);
        Array.Copy(_events, position, _events, position + 1, _count - position);
        _indexes[position] = e.Index;
        _events[position] = e;
        _count++;
        return true;
    }

    /// <summary>
    /// Removes the first events of the list.
    /// </summary>
    /// <param name="count">The number of events to remove, not greater than <see cref="Count"/>.</param>
    public void RemoveFirst(int count)
    {
        if (count <= 0)
        {
            return;
        }

        var left = _count - count;
        Array.Copy(_indexes, count, _indexes, 0, left);
        Array.Copy(_events, count, _events, 0, left);
        Array.Clear(_events, left, count);
        _count = left;
    }

    /// <summary>
    /// Removes all events; the arrays are released.
    /// </summary>
    public void Clear()
    {
        _indexes = Array.Empty<long>();
        _events = Array.Empty<TE>();
        _count = 0;
    }

    /// <summary>
    /// Adds the events, in the order of the list, to the end of the target list.
    /// </summary>
    /// <param name="target">The list to add to.</param>
    public void CopyTo(List<TE> target) =>
        target.AddRange(new ArraySegment<TE>(_events, 0, _count));

    private static bool IsRemove(TE e) =>
        (e.EventFlags & EventFlags.RemoveEvent) != 0;

    private bool Merge(List<TE> events, bool replace)
    {
        // Sort the positions of the events by the index; the last event of each index decides its fate, as the
        // events applied one by one would. Array.Sort is not stable, so the last one is found by its position.
        var n = events.Count;
        var keys = new long[n];
        var positions = new int[n];
        var changed = false;
        for (var i = 0; i < n; i++)
        {
            keys[i] = events[i].Index;
            positions[i] = i;
            changed |= !IsRemove(events[i]); // any stored event is a change, even if a later one removes it
        }

        Array.Sort(keys, positions);

        var operations = 0;
        for (var i = 0; i < n;)
        {
            var key = keys[i];
            var last = positions[i];
            for (i++; i < n && keys[i] == key; i++)
            {
                last = Math.Max(last, positions[i]);
            }

            keys[operations] = key;
            positions[operations] = last;
            operations++;
        }

        // Merge the operations, now one per index in increasing order, with the list. A complete snapshot merges
        // with an empty list and is written in place when the arrays are large enough.
        var oldIndexes = _indexes;
        var oldEvents = _events;
        var oldCount = _count;
        var existing = replace ? 0 : oldCount;
        var capacity = existing + operations;
        var inPlace = existing == 0 && oldIndexes.Length >= operations;
        var newIndexes = inPlace ? oldIndexes : new long[capacity];
        var newEvents = inPlace ? oldEvents : new TE[capacity];
        var read = 0;
        var write = 0;
        for (var j = 0; j < operations; j++)
        {
            var key = keys[j];
            var e = events[positions[j]];
            while (read < existing && oldIndexes[read] < key)
            {
                newIndexes[write] = oldIndexes[read];
                newEvents[write] = oldEvents[read];
                write++;
                read++;
            }

            if (read < existing && oldIndexes[read] == key)
            {
                read++; // replaced or removed
                changed = true;
            }

            if (!IsRemove(e))
            {
                newIndexes[write] = key;
                newEvents[write] = e;
                write++;
            }
        }

        var rest = existing - read;
        Array.Copy(oldIndexes, read, newIndexes, write, rest);
        Array.Copy(oldEvents, read, newEvents, write, rest);
        write += rest;
        if (inPlace && write < oldCount)
        {
            Array.Clear(newEvents, write, oldCount - write); // release the events of the replaced snapshot
        }

        _indexes = newIndexes;
        _events = newEvents;
        _count = write;

        // The stored events have no flags; clear them after the removals were recognized by their flags.
        foreach (var e in events)
        {
            if (!IsRemove(e))
            {
                e.EventFlags = 0;
            }
        }

        return changed;
    }

    private void Grow(int min)
    {
        var capacity = Math.Max(Math.Max(_indexes.Length * 2, 4), min);
        Array.Resize(ref _indexes, capacity);
        Array.Resize(ref _events, capacity);
    }
}
