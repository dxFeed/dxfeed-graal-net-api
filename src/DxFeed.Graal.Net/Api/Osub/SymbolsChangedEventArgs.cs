// <copyright file="SymbolsChangedEventArgs.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace DxFeed.Graal.Net.Api.Osub;

/// <summary>
/// Provides the symbols of the <see cref="DXFeedSubscription.SymbolsAdded"/> and
/// <see cref="DXFeedSubscription.SymbolsRemoved"/> events, and of the <see cref="DXPublisherSubscription.SymbolsAdded"/>
/// and <see cref="DXPublisherSubscription.SymbolsRemoved"/> events.
/// </summary>
public sealed class SymbolsChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SymbolsChangedEventArgs"/> class.
    /// </summary>
    /// <param name="symbols">The added or removed symbols; they are copied.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="symbols"/> is <c>null</c>.</exception>
    public SymbolsChangedEventArgs(IEnumerable<object> symbols) =>
        Symbols = ImmutableHashSet.CreateRange(symbols ?? throw new ArgumentNullException(nameof(symbols)));

    /// <summary>
    /// Gets the added or removed symbols, as a read-only set.
    /// The symbols are decorated as the subscription holds them: for example, a symbol added to a subscription as a
    /// <see cref="TimeSeriesSubscriptionSymbol"/> is reported as a <see cref="TimeSeriesSubscriptionSymbol"/>.
    /// </summary>
    public ISet<object> Symbols { get; }
}
