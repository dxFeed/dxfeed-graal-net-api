// <copyright file="GlossaryNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Interop;

namespace DxFeed.Graal.Net.Native.Glossary;

/// <summary>
/// The calls shared by the glossary types: status checks with the mapping of Java exceptions,
/// strings returned by the SDK, and <c>equals</c>, <c>hashCode</c> and <c>toString</c> of the Java objects.
/// Every function here is a <c>dxfg_v4_</c> function.
/// </summary>
internal static class GlossaryNative
{
    /// <summary>
    /// Gets the isolate thread of the calling thread.
    /// </summary>
    public static nint CurrentThread => IsolateThread.CurrentThread;

    /// <summary>
    /// Checks the status of a <c>dxfg_v4_</c> call and throws when it failed.
    /// A Java <c>IllegalArgumentException</c> (or <c>NumberFormatException</c>) becomes an <see cref="ArgumentException"/>
    /// and a Java <c>ArithmeticException</c> becomes an <see cref="ArithmeticException"/>,
    /// with the <see cref="JavaException"/> as the inner exception; other Java exceptions are thrown as they are.
    /// </summary>
    /// <param name="thread">The isolate thread the call was made on.</param>
    /// <param name="status">The status the call returned.</param>
    public static void Check(nint thread, int status)
    {
        if (status >= 0)
        {
            return;
        }

        try
        {
            ErrorCheck.SafeCallOnThread(thread, status);
        }
        catch (JavaException e) when (Map(e) is { } mapped)
        {
            throw mapped;
        }

        throw new JavaException($"The native call failed with status {status} and no exception", null, null);
    }

    /// <summary>
    /// Checks the status of a call that returned a new handle and takes the ownership of the handle.
    /// </summary>
    /// <param name="thread">The isolate thread the call was made on.</param>
    /// <param name="status">The status the call returned.</param>
    /// <param name="handle">The handle the call returned.</param>
    /// <returns>The handle, owned by the returned object.</returns>
    public static GlossaryHandle TakeHandle(nint thread, int status, nint handle)
    {
        Check(thread, status);
        return new GlossaryHandle(handle);
    }

    /// <summary>
    /// Checks the status of a call that returned a string, copies the string and releases the native one.
    /// </summary>
    /// <param name="thread">The isolate thread the call was made on.</param>
    /// <param name="status">The status the call returned.</param>
    /// <param name="str">The UTF-8 string the call returned.</param>
    /// <returns>The copy of the string; an empty string for a <c>NULL</c> one.</returns>
    public static string TakeString(nint thread, int status, nint str)
    {
        Check(thread, status);
        try
        {
            return Utf8StringMarshaler.PtrToStringUTF8(str) ?? string.Empty;
        }
        finally
        {
            ReleaseString(thread, str);
        }
    }

    /// <summary>
    /// Checks the status of a call that returned a string or <c>NULL</c>, copies the string and releases the native one.
    /// </summary>
    /// <param name="thread">The isolate thread the call was made on.</param>
    /// <param name="status">The status the call returned.</param>
    /// <param name="str">The UTF-8 string the call returned, or <c>0</c>.</param>
    /// <returns>The copy of the string, or <c>null</c> for a <c>NULL</c> one.</returns>
    public static string? TakeStringOrNull(nint thread, int status, nint str)
    {
        Check(thread, status);
        if (str == 0)
        {
            return null;
        }

        try
        {
            return Utf8StringMarshaler.PtrToStringUTF8(str);
        }
        finally
        {
            ReleaseString(thread, str);
        }
    }

    /// <summary>
    /// Allocates a NUL-terminated UTF-8 copy of the string; release it with <see cref="FreeUtf8"/>.
    /// </summary>
    /// <param name="value">The string, or <c>null</c>.</param>
    /// <param name="paramName">The name of the public parameter the string came from.</param>
    /// <returns>The pointer to the copy, or <c>0</c> for <c>null</c>.</returns>
    /// <exception cref="ArgumentException">If the string contains a NUL character, which a C string cannot carry:
    /// the native code would see only the part before it.</exception>
    public static nint ToUtf8(string? value, string paramName)
    {
        if (HasNul(value))
        {
            throw new ArgumentException("The string must not contain a NUL character.", paramName);
        }

        return Utf8StringMarshaler.StringToCoTaskMemUTF8(value);
    }

    /// <summary>
    /// Returns whether the string contains a NUL character, which a C string cannot carry.
    /// </summary>
    /// <param name="value">The string, or <c>null</c>.</param>
    /// <returns><c>true</c> if the string is not <c>null</c> and contains a NUL character.</returns>
    public static bool HasNul(string? value) =>
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        value != null && value.Contains('\0');
#else
        value != null && value.IndexOf('\0') >= 0;
#endif

    /// <summary>
    /// Frees a string allocated with <see cref="ToUtf8"/>.
    /// </summary>
    /// <param name="ptr">The pointer to the string; <c>0</c> is ignored.</param>
    public static void FreeUtf8(nint ptr)
    {
        if (ptr != 0)
        {
            Utf8StringMarshaler.ZeroFreeCoTaskMemUTF8(ptr);
        }
    }

    /// <summary>
    /// Returns whether two Java objects are equal (<c>dxfg_v4_Object_equals</c>).
    /// </summary>
    /// <param name="handle">The first object.</param>
    /// <param name="other">The second object.</param>
    /// <returns><c>true</c> if <c>handle.equals(other)</c> is <c>true</c> in Java.</returns>
    public static bool ObjectEquals(GlossaryHandle handle, GlossaryHandle other)
    {
        var thread = CurrentThread;
        Check(thread, Import.ObjectEquals(thread, handle, other, out var equal));
        return equal != 0;
    }

    /// <summary>
    /// Returns the hash code of the Java object (<c>dxfg_v4_Object_hashCode</c>).
    /// </summary>
    /// <param name="handle">The object.</param>
    /// <returns>The Java hash code.</returns>
    public static int ObjectHashCode(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        Check(thread, Import.ObjectHashCode(thread, handle, out var hashCode));
        return hashCode;
    }

    /// <summary>
    /// Returns the string form of the Java object (<c>dxfg_v4_Object_toString</c>).
    /// </summary>
    /// <param name="handle">The object.</param>
    /// <returns>The result of Java <c>toString()</c>.</returns>
    public static string ObjectToString(GlossaryHandle handle)
    {
        var thread = CurrentThread;
        return TakeString(thread, Import.ObjectToString(thread, handle, out var str), str);
    }

    /// <summary>
    /// Clones the handles of a <c>dxfg_v4_cfi_value_list</c> into owned handles and releases the list
    /// (<c>dxfg_v4_cfi_value_list_release</c> frees the element handles, so they are cloned first).
    /// </summary>
    /// <param name="thread">The isolate thread the list was returned on.</param>
    /// <param name="status">The status of the call that returned the list.</param>
    /// <param name="list">The list.</param>
    /// <returns>The owned handles in the order of the list.</returns>
    public static unsafe List<GlossaryHandle> TakeCfiValueList(nint thread, int status, ListNative<JavaObjectHandle>* list)
    {
        Check(thread, status);
        var handles = new List<GlossaryHandle>();
        try
        {
            if (list == null)
            {
                return handles;
            }

            for (var i = 0; i < list->Size; i++)
            {
                Check(thread, Import.Clone(thread, (nint)list->Elements[i], out var clone));
                handles.Add(new GlossaryHandle(clone));
            }

            return handles;
        }
        catch (Exception)
        {
            foreach (var handle in handles)
            {
                handle.Dispose();
            }

            throw;
        }
        finally
        {
            if (list != null)
            {
                Check(thread, Import.ReleaseCfiValueList(thread, list));
            }
        }
    }

    private static void ReleaseString(nint thread, nint str)
    {
        if (str != 0)
        {
            Check(thread, Import.ReleaseString(thread, str));
        }
    }

    private static Exception? Map(JavaException e) =>
        e.JavaClassName switch
        {
            "java.lang.IllegalArgumentException" or "java.lang.NumberFormatException" =>
                new ArgumentException(e.Message, e),
            "java.lang.ArithmeticException" => new ArithmeticException(e.Message, e),
            _ => null,
        };

    private static unsafe class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_String_release")]
        public static extern int ReleaseString(nint thread, nint str);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Object_equals")]
        public static extern int ObjectEquals(nint thread, GlossaryHandle handle, GlossaryHandle other, out int equal);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Object_hashCode")]
        public static extern int ObjectHashCode(nint thread, GlossaryHandle handle, out int hashCode);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_Object_toString")]
        public static extern int ObjectToString(nint thread, GlossaryHandle handle, out nint str);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_clone")]
        public static extern int Clone(nint thread, nint handle, out nint clone);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_cfi_value_list_release")]
        public static extern int ReleaseCfiValueList(nint thread, ListNative<JavaObjectHandle>* list);
    }
}
