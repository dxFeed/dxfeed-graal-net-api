// <copyright file="InstrumentProfileCollector.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using DxFeed.Graal.Net.Native.Executors;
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
    /// notified twice, until it is removed twice. An exception thrown by the listener is caught and logged by its
    /// type and stack trace (see <see cref="Logging"/>); later updates still notify the listener.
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
    /// This is a shortcut for <see cref="UpdateInstrumentProfiles"/> of a list of one profile without a generation.
    /// </summary>
    /// <param name="ip">The instrument profile update.</param>
    /// <exception cref="ArgumentNullException">If the profile is <c>null</c>.</exception>
    public void UpdateInstrumentProfile(InstrumentProfile ip)
    {
        if (ip == null)
        {
            throw new ArgumentNullException(nameof(ip));
        }

        handle.UpdateInstrumentProfile(ip);
    }

    /// <summary>
    /// Updates a list of instrument profile and assign them a generation tag.
    /// A generation tag can be later use with <see cref="RemoveGenerations"/> method.
    /// <br/>
    /// Removal of instrument profile is represented by an <see cref="InstrumentProfile"/> instance with a
    /// <see cref="InstrumentProfile.Type"/> equal to <c>InstrumentProfileType.REMOVED.Name</c>.
    /// <br/>
    /// The profiles are applied one by one, and the update listeners are notified once, if any profile changed.
    /// A profile of a symbol that the collector already has replaces the previous one and gets the given generation.
    /// The collector stores copies of the profiles: a later change of a given instance does not change the collector.
    /// </summary>
    /// <param name="profiles">The list of instrument profiles; an empty list does nothing.</param>
    /// <param name="generation">The generation tag, may be <c>null</c> (the profiles get no generation).</param>
    /// <exception cref="ArgumentNullException">If the list is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If the list contains <c>null</c>; no profile is applied then.</exception>
    public void UpdateInstrumentProfiles(
        IEnumerable<InstrumentProfile> profiles,
        InstrumentProfileGeneration? generation)
    {
        if (profiles == null)
        {
            throw new ArgumentNullException(nameof(profiles));
        }

        var list = new List<InstrumentProfile>(profiles);
        if (list.Contains(null!))
        {
            throw new ArgumentException("The list contains null.", nameof(profiles));
        }

        if (list.Count == 0)
        {
            return;
        }

        handle.UpdateInstrumentProfiles(list, generation?.Handle);
    }

    /// <summary>
    /// Removes instrument profiles with non-null generation tags from a given set.
    /// The update listeners are notified about the removed profiles (as profiles with the type
    /// <c>InstrumentProfileType.REMOVED.Name</c>) once, if any profile was removed.
    /// Note, that this method takes O(N) time, where N is the number of stored instrument profiles in this collector.
    /// It shall be used sparingly.
    /// </summary>
    /// <param name="generations">The generation tags; an empty set does nothing.</param>
    /// <exception cref="ArgumentNullException">If the set is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If the set contains <c>null</c>.</exception>
    public void RemoveGenerations(IEnumerable<InstrumentProfileGeneration> generations)
    {
        if (generations == null)
        {
            throw new ArgumentNullException(nameof(generations));
        }

        var handles = new List<InstrumentProfileGenerationHandle>();
        foreach (var generation in generations)
        {
            if (generation == null)
            {
                throw new ArgumentException("The set contains null.", nameof(generations));
            }

            handles.Add(generation.Handle);
        }

        if (handles.Count == 0)
        {
            return;
        }

        handle.RemoveGenerations(handles);
    }

    /// <summary>
    /// Changes executor for processing instrument profile update notifications.
    /// By default, single-threaded executor of the native library is used to process updates asynchronously.
    /// <br/>
    /// With an <see cref="InPlaceExecutor"/> the update listeners are notified only when
    /// <see cref="InPlaceExecutor.ProcessAllPendingTasks"/> is called, on the calling thread: an executor that is never
    /// run leaves the listeners without notifications.
    /// </summary>
    /// <param name="executor">The executor for processing instrument profile update notifications.</param>
    /// <exception cref="ArgumentNullException">If the executor is <c>null</c>.</exception>
    public void SetExecutor(InPlaceExecutor executor)
    {
        if (executor == null)
        {
            throw new ArgumentNullException(nameof(executor));
        }

        handle.SetExecutor(executor);
    }

    internal InstrumentProfileCollectorHandle GetHandle() =>
        handle;
}
