// <copyright file="JavaExceptionHandle.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.ErrorHandling;

/// <summary>
/// Represents a handle to a Java exception object.
/// </summary>
/// <remarks>
/// This class provides functionality for managing Java exception objects
/// when interacting with Java code from .NET. It encapsulates native methods to interact with
/// Java exceptions, allowing .NET code to properly handle these exceptions.
/// The class also includes methods to check for existing Java exceptions in the current thread,
/// retrieve and clear them, and convert them to .NET exceptions for seamless error handling
/// across the interop boundary.
/// </remarks>
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global", Justification = "Created by marshaler")]
internal sealed class JavaExceptionHandle : JavaHandle
{
    /// <summary>
    /// Checks for the existence of a Java exception on the current thread
    /// and throws a <see cref="JavaException"/> if one is found.
    /// </summary>
    /// <exception cref="JavaException">If a Java exception is present on the current thread.</exception>
    public static void ThrowIfJavaThreadExceptionExists()
    {
        using var exceptionHandle = Import.GetAndClearThreadException(CurrentThread);
        if (exceptionHandle.IsInvalid)
        {
            return;
        }

        exceptionHandle.ThrowException();
    }

    /// <summary>
    /// Checks for the existence of a Java exception on the given isolate thread
    /// and throws a <see cref="JavaException"/> if one is found.
    /// For the code that runs in a callback of the SDK and makes its calls with the thread the callback received.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <exception cref="JavaException">If a Java exception is present on the thread.</exception>
    public static void ThrowIfJavaThreadExceptionExists(nint thread)
    {
        if (Import.GetAndClearThreadExceptionV4(thread, out var exception) < 0)
        {
            throw new JavaException("Failed to get the exception of the thread", null, null);
        }

        var javaException = TakeException(thread, exception);
        if (javaException != null)
        {
            throw javaException;
        }
    }

    /// <summary>
    /// Converts a native exception (<c>dxfg_exception_t</c>) to a <see cref="JavaException"/> and releases it.
    /// </summary>
    /// <param name="thread">The isolate thread of the calling thread.</param>
    /// <param name="exception">The native exception; <c>0</c> gives <c>null</c>.</param>
    /// <returns>The exception, or <c>null</c> if <paramref name="exception"/> is <c>0</c>.</returns>
    public static JavaException? TakeException(nint thread, nint exception)
    {
        if (exception == 0)
        {
            return null;
        }

        try
        {
            return ToJavaException(exception);
        }
        finally
        {
            // The release does not fail (see dxfg_v4_Exception_release).
            _ = Import.ReleaseV4(thread, exception);
        }
    }

    public void ThrowException()
    {
        if (IsInvalid)
        {
            return;
        }

        throw ToJavaException(handle);
    }

    /// <inheritdoc/>
    protected override void Release() =>
        Import.Release(CurrentThread, handle);

    private static JavaException ToJavaException(nint exception)
    {
        var exceptionInfo = Marshal.PtrToStructure<JavaExceptionInfo>(exception);
        return new JavaException(exceptionInfo.Message, exceptionInfo.ClassName, exceptionInfo.StackTrace);
    }

    [StructLayout(LayoutKind.Sequential)]
    private record struct JavaExceptionInfo(
        [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string? ClassName,
        [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string? Message,
        [MarshalAs(UnmanagedType.CustomMarshaler, MarshalTypeRef = typeof(StringMarshaler))] string? StackTrace);

    /// <summary>
    /// Internal class containing the import definitions for native methods.
    /// The location of imported functions is in the header files <c>"dxfg_catch_exception.h"</c>.
    /// </summary>
    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            EntryPoint = "dxfg_Exception_release")]
        public static extern void Release(nint thread, nint exception);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            EntryPoint = "dxfg_get_and_clear_thread_exception_t")]
        public static extern JavaExceptionHandle GetAndClearThreadException(nint thread);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            EntryPoint = "dxfg_v4_Exception_release")]
        public static extern int ReleaseV4(nint thread, nint exception);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            EntryPoint = "dxfg_v4_get_and_clear_thread_exception")]
        public static extern int GetAndClearThreadExceptionV4(nint thread, out nint exception);
    }
}
