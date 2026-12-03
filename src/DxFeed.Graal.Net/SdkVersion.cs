// <copyright file="SdkVersion.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Graal;

namespace DxFeed.Graal.Net;

/// <summary>
/// The version of the Graal Native SDK release that the loaded native library belongs to.
/// </summary>
public static class SdkVersion
{
    /// <summary>
    /// Gets the version of the Graal Native SDK release that the loaded native library belongs to, such as
    /// <c>3.20.0</c>: the version of the <c>DxFeed.Graal.Native</c> package that the application runs with.
    /// <para>
    /// The call creates the isolate if the API has not created it yet and needs no endpoint, so it also checks
    /// the arguments set with <see cref="IsolateArguments.Set"/>.
    /// </para>
    /// </summary>
    /// <returns>The version.</returns>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.13.0.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.GraalException">If the isolate could not be created, for example with
    /// <see cref="Native.ErrorHandling.GraalErrorCode.ArgumentParsingFailed"/> for a wrong isolate argument.
    /// </exception>
    /// <exception cref="Native.ErrorHandling.JavaException">If the version could not be read.</exception>
    public static string Get()
    {
        nint thread = Isolate.CurrentThread;
        int status;
        nint version;
        try
        {
            status = Import.GetVersion(thread, out version);
        }
        catch (EntryPointNotFoundException e)
        {
            throw new NotSupportedException(
                "The loaded native library does not give its version: Graal Native SDK 3.13.0 or later is needed.",
                e);
        }

        return GlossaryNative.TakeString(thread, status, version);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_get_version")]
        public static extern int GetVersion(nint thread, out nint version);
    }
}
