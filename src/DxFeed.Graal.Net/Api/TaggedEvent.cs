// <copyright file="TaggedEvent.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.CompilerServices;
using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// An event returned by <see cref="EventQueue.PollTagged"/> with the tag of the subscription that delivered it: the tag
/// given to <see cref="EventQueue.Attach"/>, or <c>0</c> for a queue bound to one subscription.
/// </summary>
public readonly struct TaggedEvent : IEquatable<TaggedEvent>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TaggedEvent"/> struct.
    /// </summary>
    /// <param name="eventType">The event.</param>
    /// <param name="tag">The tag of the subscription of the event.</param>
    public TaggedEvent(IEventType eventType, long tag)
    {
        Event = eventType;
        Tag = tag;
    }

    /// <summary>
    /// Gets the event. It is <c>null</c> only in the default value of the struct.
    /// </summary>
    public IEventType Event { get; }

    /// <summary>
    /// Gets the tag of the subscription that delivered the event.
    /// </summary>
    public long Tag { get; }

    /// <summary>
    /// Returns whether two tagged events have the same event object and the same tag.
    /// </summary>
    /// <param name="left">The first tagged event.</param>
    /// <param name="right">The second tagged event.</param>
    /// <returns><c>true</c> if they are equal.</returns>
    public static bool operator ==(TaggedEvent left, TaggedEvent right) =>
        left.Equals(right);

    /// <summary>
    /// Returns whether two tagged events differ in the event object or the tag.
    /// </summary>
    /// <param name="left">The first tagged event.</param>
    /// <param name="right">The second tagged event.</param>
    /// <returns><c>true</c> if they differ.</returns>
    public static bool operator !=(TaggedEvent left, TaggedEvent right) =>
        !left.Equals(right);

    /// <summary>
    /// Deconstructs the tagged event into the event and the tag.
    /// </summary>
    /// <param name="eventType">The event.</param>
    /// <param name="tag">The tag.</param>
    public void Deconstruct(out IEventType eventType, out long tag)
    {
        eventType = Event;
        tag = Tag;
    }

    /// <summary>
    /// Returns whether the other tagged event has the same event object (by reference, as the events are mutable)
    /// and the same tag.
    /// </summary>
    /// <param name="other">The other tagged event.</param>
    /// <returns><c>true</c> if they are equal.</returns>
    public bool Equals(TaggedEvent other) =>
        ReferenceEquals(Event, other.Event) && Tag == other.Tag;

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is TaggedEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        unchecked((RuntimeHelpers.GetHashCode(Event) * 397) ^ Tag.GetHashCode());

    /// <inheritdoc/>
    public override string ToString() =>
        $"{Tag}: {Event}";
}
