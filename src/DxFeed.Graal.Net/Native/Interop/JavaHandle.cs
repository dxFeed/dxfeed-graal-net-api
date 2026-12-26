// <copyright file="JavaHandle.cs" company="Devexperts LLC">
// Copyright © 2025 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Native.Interop;

/// <summary>
/// Provides an abstract base class for Java-related handles within a .NET interop environment.
/// It is designed to manage Java object handles and ensure their proper cleanup and disposal,
/// within the context of the GraalVM Native Image.
/// <br/>
/// Inheritors must override the <see cref="Release"/> method if special cleanup logic is required.
/// The common cleanup logic is described in the <see cref="ReleaseHandle"/> method.
/// </summary>
/// <remarks>
/// This class is designed to help manage Java objects when working with native interop scenarios.
/// The derived classes should implement specific logic related to their respective Java object types,
/// and can rely on this base class for basic handle lifecycle management.
/// </remarks>
internal abstract class JavaHandle : SafeHandle
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JavaHandle"/> class.
    /// By default, this class assumes ownership of the handle.
    /// </summary>
    /// <param name="isOwnHandle">
    /// <c>true</c> to reliably let release the handle during the finalization phase; otherwise, <c>false</c>.
    /// </param>
    protected JavaHandle(bool isOwnHandle = true)
        : base(IntPtr.Zero, isOwnHandle)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JavaHandle"/> class with a specified handle value.
    /// By its default setting, this class assumes ownership of the handle.
    /// </summary>
    /// <param name="handle">The handle value to set.</param>
    /// <param name="isOwnHandle">
    /// <c>true</c> to reliably let release the handle during the finalization phase; otherwise, <c>false</c>.
    /// </param>
    protected JavaHandle(IntPtr handle, bool isOwnHandle = true)
        : base(IntPtr.Zero, isOwnHandle) =>
        SetHandle(handle);

    /// <summary>
    /// Gets a value indicating whether the handle is invalid.
    /// </summary>
    /// <returns>
    /// <c>true</c> if the handle is considered invalid (i.e., has a value of zero); otherwise, <c>false</c>.
    /// </returns>
    public override bool IsInvalid =>
        handle == IntPtr.Zero;

    /// <inheritdoc cref="IsolateThread.CurrentThread"/>
    protected static IsolateThread CurrentThread =>
        IsolateThread.CurrentThread;

    /// <summary>
    /// Returns the hash code of the Java object (<c>Object.hashCode</c>).
    /// </summary>
    /// <returns>The hash code, or <c>0</c> if the native call failed.</returns>
    public override int GetHashCode() =>
        ErrorCheck.TryCall(Import.HashCode(CurrentThread, this, out var hashCode)) ? hashCode : 0;

    public override bool Equals(object? obj)
    {
        if (obj is not JavaHandle that)
        {
            return false;
        }

        return ErrorCheck.SafeCall(Import.Equals(CurrentThread, this, that, out var equal), equal) != 0;
    }

    /// <summary>
    /// Returns the text of the Java object (<c>Object.toString</c>).
    /// </summary>
    /// <returns>The text, or <c>null</c> if the native call failed.</returns>
    public override string ToString() =>
        (ErrorCheck.TryCall(Import.ToString(CurrentThread, this, out var text)) ? text : null)!;

    /// <summary>
    /// Releases the handle ensuring associated Java resources are properly disposed of.
    /// </summary>
    /// <returns><c>true</c> if the handle was successfully released; otherwise, <c>false</c>.</returns>
    protected override bool ReleaseHandle()
    {
        try
        {
            Release();
            SetHandle(IntPtr.Zero);
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Exception in {GetType().Name} when the resource is released", e);
        }

        return false;
    }

    /// <summary>
    /// Releases the associated resources, performing error checks against the native call.
    /// This method can be overridden by derived classes to provide specialized release logic.
    /// </summary>
    /// <exception cref="JavaException"> If error occured.</exception>
    protected virtual void Release() =>
        ErrorCheck.SafeCall(Import.Release(CurrentThread, handle));

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(
            nint thread,
            nint handle);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_Object_hashCode")]
        public static extern int HashCode(nint thread, JavaHandle handle, out int hashCode);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_Object_equals")]
        public static extern int Equals(nint thread, JavaHandle handle, JavaHandle other, out int equal);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Ansi,
            ExactSpelling = true,
            BestFitMapping = false,
            ThrowOnUnmappableChar = true,
            EntryPoint = "dxfg_v4_Object_toString")]
        public static extern int ToString(
            nint thread,
            JavaHandle handle,
            [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))]
            out string? text);
    }
}
