// <copyright file="InstrumentProfileGenerationHandle.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Ipf;

/// <summary>
/// The Java object (<c>new Object()</c>, <c>dxfg_v4_java_object_handler</c>) of a generation tag of the profiles of an
/// instrument profile collector. The collector keeps its own reference to the object, so the release of the handle
/// does not change the profiles of the generation.
/// </summary>
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class InstrumentProfileGenerationHandle : JavaHandle
{
    public static InstrumentProfileGenerationHandle Create() =>
        SafeCall(Import.New(CurrentThread, out var result), result);

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Object_new")]
        public static extern int New(nint thread, out InstrumentProfileGenerationHandle result);
    }
}
