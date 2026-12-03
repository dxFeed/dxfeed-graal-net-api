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

    private readonly Func<string, bool> _probe;
    private readonly ConcurrentDictionary<string, bool> _cache = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="FeatureNative"/> class over a probe, with an empty cache.
    /// </summary>
    /// <param name="probe">Returns whether the library supports the named feature.</param>
    internal FeatureNative(Func<string, bool> probe) =>
        _probe = probe;

    /// <summary>
    /// Gets the instance that asks the loaded native library.
    /// </summary>
    public static FeatureNative Default { get; } = new(IsSupportedByLibrary);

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
            throw new NotSupportedException(
                $"The Graal Native SDK library does not support the feature \"{name}\": " +
                $"version {sinceVersion} or later is needed.");
        }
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
    }
}
