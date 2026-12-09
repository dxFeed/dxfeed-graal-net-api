// <copyright file="ThreadExitManager.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Utils;

// Element Must Begin With Upper Case Letter. Ignored, for simplify import native library classes.
#pragma warning disable SA1300

namespace DxFeed.Graal.Net.Native.Interop;

/// <summary>
/// Provides a method for registering a callback for a thread exit event.
/// This class is platform dependent and uses native library imports.
/// </summary>
internal static class ThreadExitManager
{
    /// <inheritdoc cref="RegisterCallback"/>
    private static readonly Func<nint, nint> RegisterCallbackDelegate;

    /// <inheritdoc cref="UnregisterCallback"/>
    private static readonly Action<nint> UnregisterCallbackDelegate;

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static readonly Action<nint, nint> EnableCallbackForCurrentThreadDelegate;

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static readonly Func<nint, nint> GetValueForCurrentThreadDelegate;

    /// <summary>
    /// Initializes static members of the <see cref="ThreadExitManager"/> class.
    /// If the current operating system is not supported, all methods will throw <see cref="NotSupportedException"/>.
    /// </summary>
    static ThreadExitManager()
    {
        if (PlatformUtils.IsWindows)
        {
            RegisterCallbackDelegate = RegisterCallbackWindows;
            UnregisterCallbackDelegate = UnregisterCallbackWindows;
            EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadWindows;
            GetValueForCurrentThreadDelegate = GetValueForCurrentThreadWindows;
        }
        else if (PlatformUtils.IsMacOs)
        {
            RegisterCallbackDelegate = RegisterCallbackMacOs;
            UnregisterCallbackDelegate = UnregisterCallbackMacOs;
            EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadMacOs;
            GetValueForCurrentThreadDelegate = GetValueForCurrentThreadMacOs;
        }
        else if (PlatformUtils.IsLinux && PlatformUtils.IsMono)
        {
            RegisterCallbackDelegate = RegisterCallbackMono;
            UnregisterCallbackDelegate = UnregisterCallbackMono;
            EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadMono;
            GetValueForCurrentThreadDelegate = GetValueForCurrentThreadMono;
        }
        else if (PlatformUtils.IsLinux)
        {
            // Depending on the Linux distro, use either "libcoreclr.so" or "libpthread.so".
            // Try import "libcoreclr.so".
            RegisterCallbackDelegate = RegisterCallbackLinuxLibcoreclr;
            UnregisterCallbackDelegate = UnregisterCallbackLinuxLibcoreclr;
            EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadLinuxLibcoreclr;
            GetValueForCurrentThreadDelegate = GetValueForCurrentThreadLinuxLibcoreclr;
            var result = CheckImportLib();

            // Some linux distro have "libpthread.so".
            // Try import "libpthread.so".
            if (!result)
            {
                RegisterCallbackDelegate = RegisterCallbackLinuxLibpthread;
                UnregisterCallbackDelegate = UnregisterCallbackLinuxLibpthread;
                EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadLinuxLibpthread;
                GetValueForCurrentThreadDelegate = GetValueForCurrentThreadLinuxLibpthread;
                result = CheckImportLib();
            }

            // Workaround. Some linux distro have "libpthread.so.0" instead of "libpthread.so".
            // For example Ubuntu 22.04 LTS, does not create a simulink on "libpthread.so" from "libpthread.so.0".
            // Try import "libpthread.so.0"
            if (!result)
            {
                RegisterCallbackDelegate = RegisterCallbackLinuxLibpthread0;
                UnregisterCallbackDelegate = UnregisterCallbackLinuxLibpthread0;
                EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadLinuxLibpthread0;
                GetValueForCurrentThreadDelegate = GetValueForCurrentThreadLinuxLibpthread0;
                result = CheckImportLib();
            }

            if (!result)
            {
                // ToDo Add log entry.
                Console.Error.WriteLine(
                    "Unable to load any of the libcoreclr.so, libpthread.so, libpthread.so.0 " +
                    "shared libraries or any of its dependencies.");
            }
        }
        else
        {
            RegisterCallbackDelegate = RegisterCallbackNotSupported;
            UnregisterCallbackDelegate = UnregisterCallbackNotSupported;
            EnableCallbackForCurrentThreadDelegate = EnableCallbackForCurrentThreadNotSupported;
            GetValueForCurrentThreadDelegate = GetValueForCurrentThreadNotSupported;
        }
    }

    /// <summary>
    /// Delegate for <see cref="RegisterCallback"/>.
    /// This delegate is called before the thread exits.
    /// </summary>
    /// <param name="threadLocalValue">
    /// Value from <see cref="EnableCallbackForCurrentThread"/>.
    /// </param>
    public delegate void ThreadExitCallback(nint threadLocalValue);

    /// <summary>
    /// Registers thread exit callback.
    /// </summary>
    /// <param name="callback">The <see cref="ThreadExitCallback"/>.</param>
    /// <returns>
    /// Returns id which can be passed to
    /// <see cref="UnregisterCallback"/> for unregister
    /// and  <see cref="EnableCallbackForCurrentThread"/> for enable callback.
    /// </returns>
    /// <exception cref="InvalidOperationException">If error occured.</exception>
    /// <exception cref="NotSupportedException">If current OS not supported.</exception>
    public static nint RegisterCallback(ThreadExitCallback callback) =>
        RegisterNativeCallback(Marshal.GetFunctionPointerForDelegate(callback));

    /// <summary>
    /// Registers a native function as the thread exit callback.
    /// The function takes the thread-local value as its only argument; its result, if any, is ignored.
    /// No managed code runs when the thread exits, so the function may run after the runtime has destroyed
    /// the managed state of the thread.
    /// </summary>
    /// <param name="callbackPtr">The address of the native function.</param>
    /// <returns>
    /// Returns id which can be passed to
    /// <see cref="UnregisterCallback"/> for unregister
    /// and  <see cref="EnableCallbackForCurrentThread"/> for enable callback.
    /// </returns>
    /// <exception cref="InvalidOperationException">If error occured.</exception>
    /// <exception cref="NotSupportedException">If current OS not supported.</exception>
    public static nint RegisterNativeCallback(nint callbackPtr) =>
        RegisterCallbackDelegate(callbackPtr);

    /// <summary>
    /// Unregisters thread exit callback that has been registers with <see cref="RegisterCallback"/>.
    /// NOTE: Callback may be called as a result of this method call on some platforms.
    /// </summary>
    /// <param name="callbackId">The callback id returned from <see cref="RegisterCallback"/>.</param>
    /// <exception cref="InvalidOperationException">If error occured.</exception>
    /// <exception cref="NotSupportedException">If current OS not supported.</exception>
    public static void UnregisterCallback(nint callbackId) =>
        UnregisterCallbackDelegate(callbackId);

    /// <summary>
    /// Enables a thread exit event(with specified thread-local value) for the current thread.
    /// The callback will be called before the thread exit in the same thread.
    /// </summary>
    /// <param name="callbackId">The callback id returned from <see cref="RegisterCallback"/>.</param>
    /// <param name="threadLocalValue">
    /// The thread-local variable which be passed to <see cref="ThreadExitCallback"/>.
    /// </param>
    /// <exception cref="InvalidOperationException">If error occured.</exception>
    /// <exception cref="NotSupportedException">If current OS not supported.</exception>
    public static void EnableCallbackForCurrentThread(nint callbackId, nint threadLocalValue) =>
        EnableCallbackForCurrentThreadDelegate(callbackId, threadLocalValue);

    /// <summary>
    /// Gets the thread-local value of the callback for the current thread: the value given to
    /// <see cref="EnableCallbackForCurrentThread"/>, or <c>0</c> if the callback is not enabled for the thread.
    /// </summary>
    /// <param name="callbackId">The callback id returned from <see cref="RegisterCallback"/>.</param>
    /// <returns>The thread-local value, or <c>0</c>.</returns>
    /// <exception cref="NotSupportedException">If current OS not supported.</exception>
    public static nint GetValueForCurrentThread(nint callbackId) =>
        GetValueForCurrentThreadDelegate(callbackId);

    /// <inheritdoc cref="RegisterCallback"/>
    private static nint RegisterCallbackWindows(nint callbackPtr)
    {
        var callbackId = WindowsThreadImport.FlsAlloc(callbackPtr);

        if (callbackId == WindowsThreadImport.FlsOutOfIndexes)
        {
            throw new InvalidOperationException("FlsAlloc failed: " + Marshal.GetLastWin32Error());
        }

        return callbackId;
    }

    /// <inheritdoc cref="RegisterCallback"/>
    private static unsafe nint RegisterCallbackMacOs(nint callbackPtr)
    {
        // pthread_key_t is unsigned long on macOS: 8 bytes, not the 4 of an int.
        nuint callbackId;
        CheckCall(MacOsThreadImport.pthread_key_create(new IntPtr(&callbackId), callbackPtr));
        return (nint)callbackId;
    }

    /// <inheritdoc cref="RegisterCallback"/>
    private static unsafe nint RegisterCallbackLinuxLibcoreclr(nint callbackPtr)
    {
        int callbackId;
        CheckCall(LinuxLibcoreclrImport.pthread_key_create(new IntPtr(&callbackId), callbackPtr));
        return callbackId;
    }

    /// <inheritdoc cref="RegisterCallback"/>
    private static unsafe nint RegisterCallbackLinuxLibpthread(nint callbackPtr)
    {
        int callbackId;
        CheckCall(LinuxLibpthreadImport.pthread_key_create(new IntPtr(&callbackId), callbackPtr));
        return callbackId;
    }

    /// <inheritdoc cref="RegisterCallback"/>
    private static unsafe nint RegisterCallbackLinuxLibpthread0(nint callbackPtr)
    {
        int callbackId;
        CheckCall(LinuxLibpthread0Import.pthread_key_create(new IntPtr(&callbackId), callbackPtr));
        return callbackId;
    }

    /// <inheritdoc cref="RegisterCallback"/>
    private static unsafe nint RegisterCallbackMono(nint callbackPtr)
    {
        int callbackId;
        CheckCall(MonoThreadImport.pthread_key_create(new IntPtr(&callbackId), callbackPtr));
        return callbackId;
    }

    /// <inheritdoc cref="RegisterCallback"/>
    private static nint RegisterCallbackNotSupported(nint callbackPtr)
    {
        ThrowNotSupportedException();
        return -1;
    }

    /// <inheritdoc cref="UnregisterCallbackDelegate"/>
    private static void UnregisterCallbackWindows(nint callbackId)
    {
        var result = WindowsThreadImport.FlsFree((int)callbackId);

        if (!result)
        {
            throw new InvalidOperationException("FlsFree failed: " + Marshal.GetLastWin32Error());
        }
    }

    /// <inheritdoc cref="UnregisterCallback"/>
    private static void UnregisterCallbackMacOs(nint callbackId) =>
        CheckCall(MacOsThreadImport.pthread_key_delete((nuint)callbackId));

    /// <inheritdoc cref="UnregisterCallback"/>
    private static void UnregisterCallbackLinuxLibcoreclr(nint callbackId) =>
        CheckCall(LinuxLibcoreclrImport.pthread_key_delete((int)callbackId));

    /// <inheritdoc cref="UnregisterCallback"/>
    private static void UnregisterCallbackLinuxLibpthread(nint callbackId) =>
        CheckCall(LinuxLibpthreadImport.pthread_key_delete((int)callbackId));

    /// <inheritdoc cref="UnregisterCallback"/>
    private static void UnregisterCallbackLinuxLibpthread0(nint callbackId) =>
        CheckCall(LinuxLibpthread0Import.pthread_key_delete((int)callbackId));

    /// <inheritdoc cref="UnregisterCallback"/>
    private static void UnregisterCallbackMono(nint callbackId) =>
        CheckCall(MonoThreadImport.pthread_key_delete((int)callbackId));

    /// <inheritdoc cref="UnregisterCallback"/>
    private static void UnregisterCallbackNotSupported(nint callbackId) =>
        ThrowNotSupportedException();

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadWindows(nint callbackId, nint threadLocalValue)
    {
        var result = WindowsThreadImport.FlsSetValue((int)callbackId, threadLocalValue);

        if (!result)
        {
            throw new InvalidOperationException("FlsSetValue failed: " + Marshal.GetLastWin32Error());
        }
    }

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadMacOs(nint callbackId, nint threadLocalValue) =>
        CheckCall(MacOsThreadImport.pthread_setspecific((nuint)callbackId, threadLocalValue));

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadLinuxLibcoreclr(nint callbackId, nint threadLocalValue) =>
        CheckCall(LinuxLibcoreclrImport.pthread_setspecific((int)callbackId, threadLocalValue));

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadLinuxLibpthread(nint callbackId, nint threadLocalValue) =>
        CheckCall(LinuxLibpthreadImport.pthread_setspecific((int)callbackId, threadLocalValue));

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadLinuxLibpthread0(nint callbackId, nint threadLocalValue) =>
        CheckCall(LinuxLibpthread0Import.pthread_setspecific((int)callbackId, threadLocalValue));

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadMono(nint callbackId, nint threadLocalValue) =>
        CheckCall(MonoThreadImport.pthread_setspecific((int)callbackId, threadLocalValue));

    /// <inheritdoc cref="EnableCallbackForCurrentThread"/>
    private static void EnableCallbackForCurrentThreadNotSupported(nint callbackId, nint threadLocalValue) =>
        ThrowNotSupportedException();

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadWindows(nint callbackId) =>
        WindowsThreadImport.FlsGetValue((int)callbackId);

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadMacOs(nint callbackId) =>
        MacOsThreadImport.pthread_getspecific((nuint)callbackId);

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadLinuxLibcoreclr(nint callbackId) =>
        LinuxLibcoreclrImport.pthread_getspecific((int)callbackId);

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadLinuxLibpthread(nint callbackId) =>
        LinuxLibpthreadImport.pthread_getspecific((int)callbackId);

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadLinuxLibpthread0(nint callbackId) =>
        LinuxLibpthread0Import.pthread_getspecific((int)callbackId);

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadMono(nint callbackId) =>
        MonoThreadImport.pthread_getspecific((int)callbackId);

    /// <inheritdoc cref="GetValueForCurrentThread"/>
    private static nint GetValueForCurrentThreadNotSupported(nint callbackId)
    {
        ThrowNotSupportedException();
        return 0;
    }

    /// <summary>
    /// Checks import native lib.
    /// </summary>
    /// <returns><c>true</c> if success; otherwise <c>false</c>.</returns>
    private static bool CheckImportLib()
    {
        try
        {
            var callbackId = RegisterCallbackDelegate(0);
            UnregisterCallbackDelegate(callbackId);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks native call result.
    /// </summary>
    /// <param name="result">The result of a native call.</param>
    /// <exception cref="InvalidOperationException">If error occured.</exception>
    private static void CheckCall(int result)
    {
        if (result != 0)
        {
            throw new InvalidOperationException($"Native call failed: {result}");
        }
    }

    private static void ThrowNotSupportedException() =>
        throw new NotSupportedException($"Unsupported OS: {PlatformUtils.OsNameAndVersion}");

    /// <summary>
    /// Windows kernel32.dll imports.
    /// </summary>
    private static class WindowsThreadImport
    {
        public const string DllName = "kernel32.dll";
        public const int FlsOutOfIndexes = -1;

        [DllImport(DllName, ExactSpelling = true, SetLastError = true)]
        public static extern int FlsAlloc(nint destructorCallback);

        [DllImport(DllName, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool FlsFree(int key);

        [DllImport(DllName, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool FlsSetValue(int key, nint threadLocalValue);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern nint FlsGetValue(int key);
    }

    /// <summary>
    /// macOS libSystem.dylib imports.
    /// </summary>
    private static class MacOsThreadImport
    {
        public const string DllName = "libSystem.dylib";

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_create(nint key, nint destructorCallback);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_delete(nuint key);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_setspecific(nuint key, nint threadLocalValue);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern nint pthread_getspecific(nuint key);
    }

    /// <summary>
    /// Linux libcoreclr.so imports.
    /// </summary>
    private static class LinuxLibcoreclrImport
    {
        public const string DllName = "libcoreclr.so";

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_create(nint key, nint destructorCallback);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_delete(int key);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_setspecific(int key, nint threadLocalValue);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern nint pthread_getspecific(int key);
    }

    /// <summary>
    /// Linux libpthread.so imports.
    /// </summary>
    private static class LinuxLibpthreadImport
    {
        public const string DllName = "libpthread.so";

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_create(nint key, nint destructorCallback);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_delete(int key);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_setspecific(int key, nint threadLocalValue);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern nint pthread_getspecific(int key);
    }

    /// <summary>
    /// Linux libpthread.so.0 imports.
    /// </summary>
    private static class LinuxLibpthread0Import
    {
        public const string DllName = "libpthread.so.0";

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_create(nint key, nint destructorCallback);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_delete(int key);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_setspecific(int key, nint threadLocalValue);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern nint pthread_getspecific(int key);
    }

    /// <summary>
    /// Mono on Linux requires __Internal instead of libcoreclr.so or libpthread.so.
    /// </summary>
    private static class MonoThreadImport
    {
        public const string DllName = "__Internal";

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_create(nint key, nint destructorCallback);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_key_delete(int key);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern int pthread_setspecific(int key, nint threadLocalValue);

        [DllImport(DllName, ExactSpelling = true)]
        public static extern nint pthread_getspecific(int key);
    }
}
