// <copyright file="InstrumentProfileCollector.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;
using DxFeed.Graal.Net.Native.Ipf;

namespace DxFeed.Graal.Net.Ipf.Live;

/// <summary>
/// Collects instrument profile updates and provides the live list of instrument profiles.
/// This class contains a map that keeps a unique instrument profile per symbol.
/// This class is intended to be used with <see cref="InstrumentProfileConnection"/> as a repository
/// that keeps profiles of all known instruments.
///
/// <br/>As set of instrument profiles stored in this collector can be accessed with <see cref="View"/> method.
/// A snapshot plus a live stream of updates can be accessed with <see cref="AddUpdateListener"/> method.
///
/// <br/>Removal of instrument profile is represented by an <see cref="InstrumentProfile"/> instance
/// with a type equal to  <see cref="InstrumentProfileType.REMOVED"/>.
///
/// <br/><b>This class is thread-safe.</b>
/// </summary>
public class InstrumentProfileCollector
{
    private readonly InstrumentProfileCollectorHandle handle = InstrumentProfileCollectorHandle.Create();

    /// <summary>
    /// Gets last modification time (in milliseconds) of instrument profiles or zero if it is unknown.
    /// Note, that while the time is represented in milliseconds, the actual granularity of time here is a second.
    /// </summary>
    /// <returns>Last modification time (in milliseconds) of instrument profiles or zero if it is unknown.</returns>
    public long GetLastUpdateTime() =>
        handle.GetLastUpdateTime();

    /// <summary>
    /// Gets a concurrent view of the set of instrument profiles.
    /// Note, that removal of instrument profile is represented by an <see cref="InstrumentProfile"/> instance with a
    /// <see cref="InstrumentProfileType"/> equal to
    /// <c>InstrumentProfileType.REMOVED</c>
    /// Normally, this view exposes only non-removed profiles. However, if iteration is concurrent with removal,
    /// then a removed instrument profile (with a removed type) can be exposed by this view.
    /// </summary>
    /// <returns>A concurrent view of the set of instrument profiles.</returns>
    public IEnumerable<InstrumentProfile> View() =>
        handle.View();

    /// <summary>
    /// Adds listener that is notified about any updates in the set of instrument profiles.
    /// If a set of instrument profiles is not empty, then this listener will be immediately notified.
    /// The registrations of a listener are kept apart per collector. A listener added twice to one collector is
    /// notified twice, until it is removed twice. An exception thrown by the listener is caught and printed to
    /// the standard error; later updates still notify the listener.
    /// </summary>
    /// <param name="listener">The profile update listener.</param>
    /// <exception cref="System.ArgumentNullException">If the listener is <c>null</c>.</exception>
    public void AddUpdateListener(InstrumentProfileUpdateListener listener) =>
        handle.AddUpdateListener(listener);

    /// <summary>
    /// Removes listener that is notified about any updates in the set of instrument profiles.
    /// A listener added several times loses one registration per call. A listener not added to this collector
    /// is ignored. A notification that the collector has already started or queued may still reach the listener
    /// after this method returns.
    /// </summary>
    /// <param name="listener">The profile update listener.</param>
    /// <exception cref="System.ArgumentNullException">If the listener is <c>null</c>.</exception>
    public void RemoveUpdateListener(InstrumentProfileUpdateListener listener) =>
        handle.RemoveUpdateListener(listener);

    /// <summary>
    /// Applies a single instrument profile update to the collector (add, change, or logical remove).
    /// </summary>
    /// <param name="ip">The instrument profile update.</param>
    public void UpdateInstrumentProfile(InstrumentProfile ip) =>
        handle.UpdateInstrumentProfile(ip);

    internal InstrumentProfileCollectorHandle GetHandle() =>
        handle;
}
