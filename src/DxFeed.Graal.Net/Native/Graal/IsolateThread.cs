// <copyright file="IsolateThread.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Native.Graal;

/// <summary>
/// Represents a thread that is attached to an isolate.
/// Contains a handle that is a pointer to such a structure
/// that can be passed to an entry point as an execution context,
/// requiring the calling thread to be attached to this isolate.
/// </summary>
internal sealed class IsolateThread
{
    /// <summary>
    /// The entry point of the native library that detaches an isolate thread.
    /// </summary>
    private const string DetachThreadEntryPoint = "graal_detach_thread";

    /// <summary>
    /// Thread exit callback, used where <see cref="NativeDetachThread"/> is not found.
    /// Use static field to make sure that delegate is alive.
    /// </summary>
    private static readonly ThreadExitManager.ThreadExitCallback OnThreadExit = DetachIsolateThreadOnThreadExit;

    /// <summary>
    /// The address of <c>graal_detach_thread</c> in the native library, or <c>0</c> if the runtime cannot tell it.
    /// The thread exit callback is then the native function itself, and no managed code runs when a thread exits.
    /// The .NET 9 runtime and later destroy the managed state of a thread before the callback runs,
    /// so a managed callback would fail the process there.
    /// </summary>
    private static readonly nint NativeDetachThread = FindNativeDetachThread();

    /// <summary>
    /// Whether attached threads detach when they exit.
    /// They do with the native callback on any runtime, and with the managed callback on a runtime older than .NET 9.
    /// The runtime decides, not the target framework of the build: an application built for .NET 8 or earlier
    /// may run on a later runtime (roll forward). .NET Framework and Mono report version 4.
    /// </summary>
    private static readonly bool IsThreadExitCallbackEnabled =
        NativeDetachThread != 0 || Environment.Version.Major < 9;

    /// <summary>
    /// Registered thread exit id callback.
    /// </summary>
    private static readonly nint ThreadExitCallbackId = NativeDetachThread != 0
        ? ThreadExitManager.RegisterNativeCallback(NativeDetachThread)
        : ThreadExitManager.RegisterCallback(OnThreadExit);

    /// <summary>
    /// The isolate thread of the current managed thread, once a call has got or attached it.
    /// It saves a native call on every later call of the thread.
    /// </summary>
    [ThreadStatic]
    private static IsolateThread? _currentOfThread;

    /// <summary>
    /// Opaque pointer to such a structure can be passed to an entry point as the execution context,
    /// requiring that the calling thread has been attached to that isolate.
    /// </summary>
    private readonly nint _isolateThreadHandle;

    /// <summary>
    /// Initializes a new instance of the <see cref="IsolateThread"/> class
    /// with specified thread handle.
    /// </summary>
    /// <param name="isolateThreadHandle">
    /// The specified isolate thread handle obtained using <see cref="GraalAttachThread"/>.
    /// </param>
    private IsolateThread(nint isolateThreadHandle) =>
        _isolateThreadHandle = isolateThreadHandle;

    /// <summary>
    /// Gets the <see cref="IsolateThread"/> associated with the <see cref="Isolate"/> singleton
    /// and attached to the current managed thread.
    /// The <see cref="IsolateThread"/> is a thread-local data structure.
    /// Therefore, the <see cref="IsolateThread"/> must not be shared between threads.
    /// The resulting isolate can be passed into native function (with implicit conversion).
    /// It's the same as <see cref="Isolate"/>.<see cref="Isolate.CurrentThread"/>.
    /// </summary>
    /// <value>The <see cref="IsolateThread"/>.</value>
    public static IsolateThread CurrentThread =>
        _currentOfThread ??= GetOrAttachIsolateThread(Isolate.Instance);

    /// <summary>
    /// Gets a value indicating whether attached threads detach when they exit through <c>graal_detach_thread</c>
    /// itself, with no managed code at the thread exit.
    /// </summary>
    internal static bool HasNativeThreadExitCallback =>
        NativeDetachThread != 0;

    /// <summary>
    /// Gets a value indicating whether threads that the API attaches detach when they exit.
    /// </summary>
    internal static bool DetachesOnThreadExit =>
        IsThreadExitCallbackEnabled;

    /// <summary>
    /// Implicit conversions operator to pass <see cref="IsolateThread"/> to native calls.
    /// Simplifies interaction with native code.
    /// </summary>
    /// <param name="value">The <see cref="IsolateThread"/> value.</param>
    /// <returns>Returns isolate thread handle.</returns>
    public static implicit operator nint(IsolateThread value) =>
        value._isolateThreadHandle;

    /// <summary>
    /// Makes the current thread detach from the isolate when it exits, where the runtime allows it.
    /// Called for a thread that the API attaches: by <c>graal_attach_thread</c>, or by <c>graal_create_isolate</c>
    /// for the thread that creates the isolate. Never for a thread of the isolate itself.
    /// </summary>
    /// <param name="threadHandle">The isolate thread of the current thread.</param>
    internal static void DetachOnThreadExit(nint threadHandle)
    {
        if (IsThreadExitCallbackEnabled)
        {
            ThreadExitManager.EnableCallbackForCurrentThread(ThreadExitCallbackId, threadHandle);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the current thread detaches from the isolate when it exits:
    /// the thread exit callback is enabled for it with its isolate thread.
    /// </summary>
    /// <returns><c>true</c> if the current thread detaches on exit.</returns>
    internal static bool IsDetachOnThreadExitEnabledForCurrentThread() =>
        IsThreadExitCallbackEnabled && ThreadExitManager.GetValueForCurrentThread(ThreadExitCallbackId) != 0;

    /// <summary>
    /// Gets a value indicating whether the current thread is a thread of the isolate itself: it is attached to the
    /// isolate, but the API did not attach it, so the thread exit callback is not enabled for it. The callbacks of the
    /// native library (listeners, promise handlers, the tasks of the executors of the endpoints) run on such threads.
    /// </summary>
    /// <remarks>
    /// Where the threads that the API attaches do not detach on exit, they cannot be told apart from the threads of
    /// the isolate, and the result is always <c>false</c>. A callback that the native library runs on a thread of the
    /// application (an in-place executor) is not detected either. The call creates the isolate if it does not exist.
    /// </remarks>
    /// <returns><c>true</c> if the current thread is known to be a thread of the isolate.</returns>
    internal static bool IsCurrentThreadOfIsolate() =>
        IsThreadExitCallbackEnabled
        && GraalGetCurrentThread(Isolate.Instance) != 0
        && ThreadExitManager.GetValueForCurrentThread(ThreadExitCallbackId) == 0;

    /// <summary>
    /// Gets or attaches current thread to specified isolate.
    /// If an isolate thread has been attached, it will be detached before the current thread exit.
    /// </summary>
    /// <param name="isolate">The <see cref="Isolate"/>, to which the thread will be attached.</param>
    /// <returns>Returns created <see cref="IsolateThread"/>.</returns>
    private static IsolateThread GetOrAttachIsolateThread(Isolate isolate)
    {
        // A thread that is attached already either created the isolate, and was set to detach on exit then,
        // or is a thread of the isolate itself, which the isolate detaches.
        var threadHandle = GraalGetCurrentThread(isolate);
        if (threadHandle == 0)
        {
            // Attach a thread only when the thread has not yet been attached.
            ErrorCheck.SafeCall(GraalAttachThread(isolate, out threadHandle));
            DetachOnThreadExit(threadHandle);
        }

        return new IsolateThread(threadHandle);
    }

    /// <summary>
    /// Finds <c>graal_detach_thread</c> in the native library, looked up the way a P/Invoke call of this assembly
    /// finds it (the native assets of the package, then <see cref="ImportInfo.SearchPaths"/>).
    /// An application that redirects this library to another file with its own <c>DllImportResolver</c> or
    /// assembly load context would make the lookup find a second copy; that setup is not supported.
    /// The handle is never freed, so the library stays loaded while threads can still exit.
    /// </summary>
    /// <returns>The address of the function, or <c>0</c> if the runtime cannot find it.</returns>
    private static nint FindNativeDetachThread()
    {
        try
        {
#if NET5_0_OR_GREATER
            return NativeLibrary.TryLoad(
                       ImportInfo.DllName,
                       typeof(IsolateThread).Assembly,
                       ImportInfo.SearchPaths,
                       out var library)
                   && NativeLibrary.TryGetExport(library, DetachThreadEntryPoint, out var address)
                ? address
                : 0;
#else
            // The netstandard2.0 build has no NativeLibrary at compile time, but .NET Core 3.0 and later have it.
            // .NET Framework has not: there the export is taken from the module that DllImport loads.
            // Mono without it keeps the managed callback.
            var nativeLibrary = Type.GetType("System.Runtime.InteropServices.NativeLibrary", false);
            var tryLoad = nativeLibrary?.GetMethod(
                "TryLoad",
                new[]
                {
                    typeof(string), typeof(System.Reflection.Assembly), typeof(DllImportSearchPath?),
                    typeof(nint).MakeByRefType(),
                });
            var tryGetExport = nativeLibrary?.GetMethod(
                "TryGetExport",
                new[] { typeof(nint), typeof(string), typeof(nint).MakeByRefType() });
            if (tryLoad == null || tryGetExport == null)
            {
                return PlatformUtils.IsWindows && !PlatformUtils.IsMono ? FindDetachThreadInLoadedModule() : 0;
            }

            var loadArgs = new object?[]
            {
                ImportInfo.DllName,
                typeof(IsolateThread).Assembly,
                (DllImportSearchPath?)ImportInfo.SearchPaths,
                (nint)0,
            };
            if (!(bool)tryLoad.Invoke(null, loadArgs)!)
            {
                return 0;
            }

            var exportArgs = new object?[] { (nint)loadArgs[3]!, DetachThreadEntryPoint, (nint)0 };
            return (bool)tryGetExport.Invoke(null, exportArgs)! ? (nint)exportArgs[2]! : 0;
#endif
        }
        catch (Exception)
        {
            return 0;
        }
    }

#if !NET5_0_OR_GREATER
    /// <summary>
    /// Finds <c>graal_detach_thread</c> on Windows without <c>NativeLibrary</c> (.NET Framework): loads the native
    /// library through the DllImport of <see cref="GraalDetachThread"/>, so the runtime finds the same file as for every
    /// other call, and takes the export from that module. The module is pinned, so it stays loaded while threads can
    /// still exit.
    /// <br/>
    /// With the native callback no managed code runs when a thread exits. A managed callback would fail the process
    /// for a thread that exits after the application domain of the library is unloaded (a test host unloads the
    /// domain of the tests): the callback is then code of an unloaded domain.
    /// </summary>
    /// <returns>The address of the function, or <c>0</c> if it is not found.</returns>
    private static nint FindDetachThreadInLoadedModule()
    {
        var detachThread = typeof(IsolateThread).GetMethod(
            nameof(GraalDetachThread),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Marshal.Prelink(detachThread!);
        return WindowsModuleImport.GetModuleHandleExW(
                   WindowsModuleImport.GetModuleHandleExFlagPin,
                   ImportInfo.DllName,
                   out var module)
            ? WindowsModuleImport.GetProcAddress(module, DetachThreadEntryPoint)
            : 0;
    }
#endif

    /// <summary>
    /// Detaches isolate thread. Called before exiting the current thread.
    /// </summary>
    /// <param name="isolateThreadHandle">
    /// The specified isolate thread handle obtained using <see cref="GraalAttachThread"/>.
    /// </param>
    private static void DetachIsolateThreadOnThreadExit(nint isolateThreadHandle)
    {
        try
        {
            if (isolateThreadHandle == 0)
            {
                return;
            }

            ErrorCheck.SafeCall(GraalDetachThread(isolateThreadHandle));
        }
        catch (Exception e)
        {
            // ToDo Add a log entry.
            Console.Error.WriteLine($"Exception in IsolateThread when detaching thread: {e}");
        }
    }

    /// <summary>
    /// Attaches the current thread to the passed isolate.
    /// On success, writes the address of the
    /// created isolate thread structure to the passed pointer and returns 0.
    /// If the thread has already been attached, the call succeeds and also provides
    /// the thread's isolate thread structure.
    /// </summary>
    /// <param name="isolate">The passed isolate.</param>
    /// <param name="isolateThread">The created isolate thread.</param>
    /// <returns>Returns 0 on success, or a non-zero value on failure.</returns>
    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "graal_attach_thread")]
    private static extern GraalErrorCode GraalAttachThread(
        nint isolate,
        out nint isolateThread);

    /// <summary>
    /// Gets an isolate to which the current thread is attached, returns the address of
    /// the thread's associated isolate thread structure. If the current thread is not
    /// attached to the passed isolate or if another error occurs, returns NULL.
    /// </summary>
    /// <param name="isolate">The passed isolate.</param>
    /// <returns>Returns isolateThread on success, or a null if current thread is not attached.</returns>
    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "graal_get_current_thread")]
    private static extern nint GraalGetCurrentThread(nint isolate);

    /// <summary>
    /// Detaches the passed isolate thread from its isolate and discards any state or
    /// context that is associated with it. At the time of the call, no code may still
    /// be executing in the isolate thread's context.
    /// </summary>
    /// <param name="isolateThread">The passed isolate thread.</param>
    /// <returns>Returns 0 on success, or a non-zero value on failure.</returns>
    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = DetachThreadEntryPoint)]
    private static extern GraalErrorCode GraalDetachThread(nint isolateThread);

#if !NET5_0_OR_GREATER
    /// <summary>
    /// Windows kernel32.dll imports that find an export of a loaded module.
    /// </summary>
    private static class WindowsModuleImport
    {
        /// <summary>
        /// <c>GET_MODULE_HANDLE_EX_FLAG_PIN</c>: the module stays loaded until the process ends.
        /// </summary>
        public const int GetModuleHandleExFlagPin = 1;

        private const string DllName = "kernel32.dll";

        [DllImport(DllName, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetModuleHandleExW(int flags, string moduleName, out nint module);

        [DllImport(DllName, CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
        public static extern nint GetProcAddress(nint module, string procName);
    }
#endif
}
