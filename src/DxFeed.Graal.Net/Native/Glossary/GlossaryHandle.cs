// <copyright file="GlossaryHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Glossary;

/// <summary>
/// A handle to a Java object of the glossary package (<c>AdditionalUnderlyings</c>, <c>CFI</c>, <c>CFI.Attribute</c>,
/// <c>CFI.Value</c>, <c>PriceIncrements</c>) that a <c>dxfg_v4_</c> function returned.
/// The handle is released with <c>dxfg_v4_JavaObjectHandler_release</c> when it is disposed or collected.
/// </summary>
internal sealed class GlossaryHandle : JavaHandle
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GlossaryHandle"/> class that owns the given native handle.
    /// </summary>
    /// <param name="handle">The native handle; this instance releases it.</param>
    public GlossaryHandle(IntPtr handle)
        : base(handle)
    {
    }

    /// <inheritdoc/>
    protected override void Release()
    {
        var thread = CurrentThread;
        ErrorCheck.SafeCallOnThread(thread, Import.Release(thread, handle));
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }
}
