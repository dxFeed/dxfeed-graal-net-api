// <copyright file="EventModelChangedEventArgs.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// The data of the <see cref="AbstractIndexedEventModel{TE}.EventsChanged"/> event: the list of events of the model
/// after the change.
/// </summary>
/// <typeparam name="TE">The type of the events.</typeparam>
public sealed class EventModelChangedEventArgs<TE> : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EventModelChangedEventArgs{TE}"/> class.
    /// </summary>
    /// <param name="events">The events of the model after the change.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="events"/> is <c>null</c>.</exception>
    public EventModelChangedEventArgs(IReadOnlyList<TE> events) =>
        Events = events ?? throw new ArgumentNullException(nameof(events));

    /// <summary>
    /// Gets the events of the model after the change, ordered as the list of the model; a copy that later changes of
    /// the model do not affect.
    /// </summary>
    public IReadOnlyList<TE> Events { get; }
}
