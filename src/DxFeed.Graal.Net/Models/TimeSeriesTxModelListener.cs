// <copyright file="TimeSeriesTxModelListener.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using DxFeed.Graal.Net.Events;

namespace DxFeed.Graal.Net.Models;

/// <summary>
/// Invoked when a complete transaction (one or more) of time series events is received by
/// <see cref="TimeSeriesTxModel{TE}"/>. This behavior can be changed when building the model;
/// see <see cref="AbstractTxModel{TE}.Builder{TB,TM}.WithBatchProcessing(bool)"/>.
///
/// <p>Time series events have no sources (their source is always <see cref="IndexedEventSource.DEFAULT"/>),
/// so this listener, unlike <see cref="TxModelListener{TE}"/>, does not receive a source.</p>
///
/// <p>A transaction can also be a snapshot. In such cases, the <paramref name="isSnapshot"/> flag is set to <c>true</c>,
/// indicating that all state based on previously received events should be cleared.
/// A snapshot can also be post-processed or raw;
/// see <see cref="AbstractTxModel{TE}.Builder{TB,TM}.WithSnapshotProcessing(bool)"/>.
/// If <see cref="AbstractTxModel{TE}.Builder{TB,TM}.WithSnapshotProcessing(bool)"/> is <c>true</c>,
/// the transaction containing the snapshot can be empty (<c>events.Count == 0</c>),
/// meaning that an empty snapshot was received.</p>
/// </summary>
/// <param name="events">The list of received events representing one or more transactions.</param>
/// <param name="isSnapshot">Indicates if the events form a snapshot.</param>
/// <typeparam name="TE">The type of time series events passed to this listener.</typeparam>
public delegate void TimeSeriesTxModelListener<in TE>(IEnumerable<TE> events, bool isSnapshot)
    where TE : ITimeSeriesEvent;
