// <copyright file="FeatureNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net.Native.Features;

/// <summary>
/// Checks which features the loaded Graal Native SDK library supports (<c>dxfg_v4_system_is_feature_supported</c>),
/// so that a call to a newer function on an older library gives a clear <see cref="NotSupportedException"/>
/// instead of an <see cref="EntryPointNotFoundException"/>.
/// The answer for each feature is cached: the library does not change while the process runs.
/// </summary>
internal sealed class FeatureNative
{
    /// <summary>
    /// The runtime statistics of the isolate (<c>dxfg_v4_system_get_runtime_statistics</c>), since SDK 3.17.0.
    /// </summary>
    public const string RuntimeStatistics = "runtime_statistics";

    /// <summary>
    /// How the library was built and what runs it (<c>dxfg_v4_system_get_build_info</c>), since SDK 3.19.0.
    /// </summary>
    public const string BuildInfo = "build_info";

    /// <summary>
    /// The message connectors of an endpoint (<c>dxfg_v4_DXEndpoint_getConnectors</c> and the getters), since SDK
    /// 3.14.0. The connector listener functions of this feature are experimental.
    /// </summary>
    public const string MessageConnectors = "message_connectors";

    /// <summary>
    /// The connection errors of a connector and of an endpoint (<c>dxfg_v4_MessageConnector_getLastError</c>,
    /// <c>dxfg_v4_DXEndpoint_getLastConnectionError</c>), since SDK 3.14.0. The functions are experimental.
    /// </summary>
    public const string ConnectionErrors = "connection_errors";

    /// <summary>
    /// The I/O statistics of a connector (<c>dxfg_v4_MessageConnector_getIoStatistics</c>), since SDK 3.18.0.
    /// </summary>
    public const string MessageConnectorIoStatistics = "message_connector_io_statistics";

    /// <summary>
    /// The event queue bound to one subscription (<c>dxfg_v4_EventQueue_new</c>, <c>dxfg_v4_EventQueue_poll</c>,
    /// <c>dxfg_v4_EventQueue_close</c>), since SDK 3.13.0.
    /// </summary>
    public const string EventQueue = "event_queue";

    /// <summary>
    /// The shared event queue (<c>dxfg_v4_EventQueue_create</c>, <c>dxfg_v4_EventQueue_attach</c>,
    /// <c>dxfg_v4_EventQueue_pollTagged</c>), since SDK 3.13.0.
    /// </summary>
    public const string SharedEventQueue = "shared_event_queue";

    /// <summary>
    /// The ready signal of an event queue (<c>dxfg_v4_EventQueue_setReadySignal</c>), since SDK 3.13.0. The function
    /// is experimental.
    /// </summary>
    public const string EventQueueReadySignal = "event_queue_ready_signal";

    /// <summary>
    /// The tape writer (<c>dxfg_v4_qtp_writer_open</c> and the other functions of <c>dxfg_v4_qtp_writer.h</c>). SDK
    /// 3.20.0 reports this feature too, but these functions are there only since 3.21.0. They are experimental.
    /// </summary>
    public const string TapeWriter = "tape_writer";

    /// <summary>
    /// The revision of the experimental functions this API is built for (<c>DXFG_V4_ADVANCED_REVISION</c>).
    /// The experimental functions are called only when the library reports the same revision.
    /// </summary>
    public const int AdvancedRevision = 2;

    private readonly Func<string, bool> _probe;
    private readonly Func<int> _revisionProbe;
    private readonly ConcurrentDictionary<string, bool> _cache = new(StringComparer.Ordinal);
    private readonly object _revisionLock = new();
    private int? _revision;

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureNative"/> class over a probe, with an empty cache.
    /// The advanced revision of the library is taken to match the API.
    /// </summary>
    /// <param name="probe">Returns whether the library supports the named feature.</param>
    internal FeatureNative(Func<string, bool> probe)
        : this(probe, () => AdvancedRevision)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureNative"/> class over a feature probe and a revision probe,
    /// with an empty cache.
    /// </summary>
    /// <param name="probe">Returns whether the library supports the named feature.</param>
    /// <param name="revisionProbe">Returns the advanced revision of the library.</param>
    internal FeatureNative(Func<string, bool> probe, Func<int> revisionProbe)
    {
        _probe = probe;
        _revisionProbe = revisionProbe;
    }

    /// <summary>
    /// Gets the instance that asks the loaded native library.
    /// </summary>
    public static FeatureNative Default { get; } = new(IsSupportedByLibrary, GetAdvancedRevisionOfLibrary);

    /// <summary>
    /// Gets the advanced revision of the library: the revision of its experimental functions.
    /// A library without the revision check reports <c>0</c>, which matches no API.
    /// The answer is cached once read.
    /// </summary>
    /// <exception cref="ErrorHandling.JavaException">If the check failed in the library; the answer is not cached
    /// then, and the next call asks again.</exception>
    public int LibraryAdvancedRevision
    {
        get
        {
            lock (_revisionLock)
            {
                if (_revision == null)
                {
                    try
                    {
                        _revision = _revisionProbe();
                    }
                    catch (EntryPointNotFoundException)
                    {
                        _revision = 0;
                    }
                }

                return _revision.Value;
            }
        }
    }

    /// <summary>
    /// Returns whether the library supports the feature.
    /// A library older than SDK 3.13.0, which has no feature check, supports none of the features.
    /// An unknown name is not supported.
    /// </summary>
    /// <param name="name">The name of the feature, such as <see cref="RuntimeStatistics"/>.</param>
    /// <returns><c>true</c> if the feature is supported.</returns>
    /// <exception cref="ErrorHandling.JavaException">If the check failed in the library; the answer is not cached
    /// then, and the next call asks again.</exception>
    public bool IsSupported(string name)
    {
        if (_cache.TryGetValue(name, out var supported))
        {
            return supported;
        }

        try
        {
            supported = _probe(name);
        }
        catch (EntryPointNotFoundException)
        {
            supported = false;
        }

        _cache[name] = supported;
        return supported;
    }

    /// <summary>
    /// Throws when the library does not support the feature.
    /// </summary>
    /// <param name="name">The name of the feature, such as <see cref="RuntimeStatistics"/>.</param>
    /// <param name="sinceVersion">The first version of the Graal Native SDK that supports the feature.</param>
    /// <exception cref="NotSupportedException">If the library does not support the feature.</exception>
    public void Require(string name, string sinceVersion)
    {
        if (!IsSupported(name))
        {
            throw NotSupported(name, sinceVersion);
        }
    }

    /// <summary>
    /// Returns whether the library supports the experimental feature and its experimental functions match this API:
    /// the feature is supported and the advanced revision of the library equals <see cref="AdvancedRevision"/>.
    /// </summary>
    /// <param name="name">The name of the feature, such as <see cref="ConnectionErrors"/>.</param>
    /// <returns><c>true</c> if the experimental functions of the feature may be called.</returns>
    /// <exception cref="ErrorHandling.JavaException">If a check failed in the library.</exception>
    public bool IsExperimentalSupported(string name) =>
        IsSupported(name) && LibraryAdvancedRevision == AdvancedRevision;

    /// <summary>
    /// Throws when the library does not support the feature, or when its experimental functions do not match this API.
    /// </summary>
    /// <param name="name">The name of the feature, such as <see cref="ConnectionErrors"/>.</param>
    /// <param name="sinceVersion">The first version of the Graal Native SDK that supports the feature.</param>
    /// <exception cref="NotSupportedException">If the library does not support the feature or its experimental
    /// functions have another revision.</exception>
    public void RequireExperimental(string name, string sinceVersion)
    {
        Require(name, sinceVersion);
        var revision = LibraryAdvancedRevision;
        if (revision != AdvancedRevision)
        {
            throw new NotSupportedException(
                $"The experimental functions of the feature \"{name}\" in the Graal Native SDK library " +
                $"do not match this API: the library has advanced revision {revision}, " +
                $"the API needs revision {AdvancedRevision}.");
        }
    }

    /// <summary>
    /// Creates the exception of a library that does not support the feature.
    /// </summary>
    /// <param name="name">The name of the feature, such as <see cref="RuntimeStatistics"/>.</param>
    /// <param name="sinceVersion">The first version of the Graal Native SDK that supports the feature.</param>
    /// <returns>The exception.</returns>
    internal static NotSupportedException NotSupported(string name, string sinceVersion) =>
        new($"The Graal Native SDK library does not support the feature \"{name}\": " +
            $"version {sinceVersion} or later is needed.");

    private static int GetAdvancedRevisionOfLibrary()
    {
        var thread = GlossaryNative.CurrentThread;
        GlossaryNative.Check(thread, Import.GetAdvancedRevision(thread, out var revision));
        return revision;
    }

    private static bool IsSupportedByLibrary(string name)
    {
        var thread = GlossaryNative.CurrentThread;
        var namePtr = GlossaryNative.ToUtf8(name, nameof(name));
        try
        {
            var status = Import.IsFeatureSupported(thread, namePtr, out var supported);
            GlossaryNative.Check(thread, status);
            return supported != 0;
        }
        finally
        {
            GlossaryNative.FreeUtf8(namePtr);
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_is_feature_supported")]
        public static extern int IsFeatureSupported(nint thread, nint name, out int supported);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_get_advanced_revision")]
        public static extern int GetAdvancedRevision(nint thread, out int revision);
    }
}
