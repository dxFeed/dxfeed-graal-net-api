// <copyright file="BuildInfo.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native;
using DxFeed.Graal.Net.Native.Features;
using DxFeed.Graal.Net.Native.Glossary;

namespace DxFeed.Graal.Net;

/// <summary>
/// How the Graal Native SDK library that runs the API was built and what runs it: the version of QDS, the vendor of the
/// runtime, the target machine and the garbage collectors.
/// <para>
/// A tool records the values next to its measurements. They are text for display and records: the text may change
/// with the runtime or the build, so a program must not parse it. A value the library does not know is <c>null</c>.
/// </para>
/// </summary>
public sealed class BuildInfo
{
    private const string SinceVersion = "3.19.0";

    private BuildInfo(string? qdVersion, string? vendor, string? march, string? gc)
    {
        QdVersion = qdVersion;
        Vendor = vendor;
        March = march;
        Gc = gc;
    }

    /// <summary>
    /// Gets the version of QDS that the library is built with, such as <c>3.358</c>.
    /// </summary>
    public string? QdVersion { get; }

    /// <summary>
    /// Gets the vendor and the version of the runtime that the library is built with,
    /// such as <c>GraalVM CE 25.0.1+8.1</c>.
    /// </summary>
    public string? Vendor { get; }

    /// <summary>
    /// Gets the target machine of the build (<c>-march</c> of native-image), such as <c>compatibility</c>
    /// (the baseline CPU of the architecture) or <c>x86-64-v3</c>.
    /// </summary>
    public string? March { get; }

    /// <summary>
    /// Gets the names of the garbage collectors of the runtime, separated by <c>", "</c>. When the runtime names none,
    /// as the G1 garbage collector of <c>DxFeed.Graal.Native.Oracle.G1</c>, the garbage collector of the build, such as
    /// <c>G1 GC</c> (Graal Native SDK 3.20.0 and later; <c>null</c> before).
    /// </summary>
    public string? Gc { get; }

    /// <summary>
    /// Gets the build info of the native library.
    /// <para>
    /// The call creates the isolate if the API has not created it yet and needs no endpoint.
    /// </para>
    /// </summary>
    /// <returns>The build info.</returns>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.19.0.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If a value could not be read.</exception>
    public static BuildInfo Get() =>
        Get(FeatureNative.Default);

    /// <summary>
    /// Returns a string representation of the build info, all values on one line.
    /// </summary>
    /// <returns>The string representation.</returns>
    public override string ToString() =>
        "BuildInfo{" +
        "qdVersion = " + (QdVersion ?? "null") +
        ", vendor = " + (Vendor ?? "null") +
        ", march = " + (March ?? "null") +
        ", gc = " + (Gc ?? "null") +
        "}";

    /// <summary>
    /// Gets the build info after checking the feature with the given feature check.
    /// </summary>
    /// <param name="features">The feature check of the native library.</param>
    /// <returns>The build info.</returns>
    internal static BuildInfo Get(FeatureNative features)
    {
        features.Require(FeatureNative.BuildInfo, SinceVersion);
        return new BuildInfo(GetValue("qd_version"), GetValue("vendor"), GetValue("march"), GetValue("gc"));
    }

    /// <summary>
    /// Gets one value of the build info (<c>dxfg_v4_system_get_build_info</c>) without the feature check.
    /// </summary>
    /// <param name="key">The key, one of the <c>DXFG_V4_BUILD_INFO_</c> keys of the C API.</param>
    /// <returns>The value, or <c>null</c> for a value the library does not know and for an unknown key.</returns>
    internal static string? GetValue(string key)
    {
        var thread = GlossaryNative.CurrentThread;
        var keyPtr = GlossaryNative.ToUtf8(key, nameof(key));
        try
        {
            var status = Import.GetBuildInfo(thread, keyPtr, out var value);
            return GlossaryNative.TakeStringOrNull(thread, status, value);
        }
        finally
        {
            GlossaryNative.FreeUtf8(keyPtr);
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_get_build_info")]
        public static extern int GetBuildInfo(nint thread, nint key, out nint value);
    }
}
