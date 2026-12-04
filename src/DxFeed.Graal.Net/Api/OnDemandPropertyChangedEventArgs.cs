// <copyright file="OnDemandPropertyChangedEventArgs.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.ComponentModel;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Provides data for the <see cref="OnDemandService.PropertyChanged"/> event: the name of the changed property and its
/// old and new values.
/// </summary>
/// <remarks>
/// The values have the type of the property: <see cref="bool"/> for <see cref="OnDemandService.IsReplaySupported"/>,
/// <see cref="OnDemandService.IsReplay"/> and <see cref="OnDemandService.IsClear"/>, <see cref="double"/> for
/// <see cref="OnDemandService.Speed"/> and <see cref="DateTimeOffset"/> for <see cref="OnDemandService.Time"/>.
/// A value is <c>null</c> when the service reports none or reports a value of a type this version does not know.
/// <see cref="PropertyChangedEventArgs.PropertyName"/> is <c>null</c> when the service reports a change of several
/// properties at once; a property this version does not know keeps the name the service reports.
/// </remarks>
public sealed class OnDemandPropertyChangedEventArgs : PropertyChangedEventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OnDemandPropertyChangedEventArgs"/> class.
    /// </summary>
    /// <param name="propertyName">The name of the changed property, or <c>null</c>.</param>
    /// <param name="oldValue">The old value of the property, or <c>null</c>.</param>
    /// <param name="newValue">The new value of the property, or <c>null</c>.</param>
    public OnDemandPropertyChangedEventArgs(string? propertyName, object? oldValue, object? newValue)
        : base(propertyName)
    {
        OldValue = oldValue;
        NewValue = newValue;
    }

    /// <summary>
    /// Gets the old value of the property.
    /// </summary>
    public object? OldValue { get; }

    /// <summary>
    /// Gets the new value of the property.
    /// </summary>
    public object? NewValue { get; }
}
