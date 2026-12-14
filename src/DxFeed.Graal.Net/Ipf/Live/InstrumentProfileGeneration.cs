// <copyright file="InstrumentProfileGeneration.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.Ipf;

namespace DxFeed.Graal.Net.Ipf.Live;

/// <summary>
/// A generation tag of instrument profiles in an <see cref="InstrumentProfileCollector"/>.
/// <see cref="InstrumentProfileCollector.UpdateInstrumentProfiles"/> assigns a generation to the profiles it updates,
/// and <see cref="InstrumentProfileCollector.RemoveGenerations"/> removes the profiles of the given generations. A
/// source that merges several feeds of profiles tags the profiles of each feed with a generation of its own, so it can
/// drop the profiles of a feed that it does not receive anymore.
/// <br/>
/// A generation is equal only to itself, as a Java <c>new Object()</c> is; one instance may serve any number of
/// collectors. The instance must stay referenced as long as it is needed for
/// <see cref="InstrumentProfileCollector.RemoveGenerations"/>; the collector keeps the tag of its profiles by itself.
/// <br/><b>This class is thread-safe.</b>
/// </summary>
public sealed class InstrumentProfileGeneration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InstrumentProfileGeneration"/> class: a new generation tag, which
    /// is not equal to any other one.
    /// </summary>
    public InstrumentProfileGeneration() =>
        Handle = InstrumentProfileGenerationHandle.Create();

    internal InstrumentProfileGenerationHandle Handle { get; }
}
