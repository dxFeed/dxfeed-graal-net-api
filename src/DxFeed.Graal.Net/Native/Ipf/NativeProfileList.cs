// <copyright file="NativeProfileList.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Ipf;

/// <summary>
/// The native list of the structures of the profiles, with the handles of their custom fields.
/// The custom field handles stay referenced until the list is disposed, so the SDK reads live handles.
/// </summary>
internal sealed unsafe class NativeProfileList : IDisposable
{
    private static readonly InstrumentProfileMarshaler Marshaler = new();

    private readonly List<InstrumentProfileCustomFieldHandle> referencedHandles;

    public NativeProfileList(IReadOnlyList<InstrumentProfile> profiles)
    {
        referencedHandles = new List<InstrumentProfileCustomFieldHandle>(profiles.Count);
        Pointer = (ListNative<InstrumentProfileNative>*)Marshal.AllocHGlobal(
            sizeof(ListNative<InstrumentProfileNative>));
        Pointer->Size = 0;
        Pointer->Elements = null;
        try
        {
            Pointer->Elements = (InstrumentProfileNative**)Marshal.AllocHGlobal(
                sizeof(InstrumentProfileNative*) * profiles.Count);
            foreach (var profile in profiles)
            {
                var native = (InstrumentProfileNative*)Marshaler.ConvertManagedToNative(profile);
                Pointer->Elements[Pointer->Size++] = native;
                var handle = profile.CustomFields;
                var added = false;
                handle.DangerousAddRef(ref added);
                if (added)
                {
                    referencedHandles.Add(handle);
                }

                native->CustomFields = handle.DangerousGetHandle();
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public ListNative<InstrumentProfileNative>* Pointer { get; }

    public void Dispose()
    {
        for (var i = 0; i < Pointer->Size; ++i)
        {
            Marshaler.CleanUpFromManaged((IntPtr)Pointer->Elements[i]);
        }

        Pointer->Size = 0;
        Marshal.FreeHGlobal((IntPtr)Pointer->Elements);
        Pointer->Elements = null;
        Marshal.FreeHGlobal((IntPtr)Pointer);

        foreach (var handle in referencedHandles)
        {
            handle.DangerousRelease();
        }

        referencedHandles.Clear();
    }
}
