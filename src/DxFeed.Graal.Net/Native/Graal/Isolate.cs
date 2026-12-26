// <copyright file="Isolate.cs" company="Devexperts LLC">
// Copyright © 2024 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Utils;
using Microsoft.Extensions.Configuration;

namespace DxFeed.Graal.Net.Native.Graal;

/// <summary>
/// Represents an isolate (a JVM instance).
/// Contains a handle that is a pointer to the runtime data structure for the isolate.
/// <br/>
/// This project intentionally uses only one isolate instance for the following reasons:
/// <ul>
/// <li>
/// Old open issue on GitHub associated with a memory leak.
/// <a href="https://github.com/oracle/graal/issues/3474">Memory Leak on graal_isolatethread_t</a>.
/// </li>
/// <li>
/// There are no business cases associated with the creation of multiple isolates.
/// </li>
/// <li>
/// User error-prone logic when mixing multiple isolates.
/// </li>
/// </ul>
/// Each native method is associated with a specific <see cref="Isolate"/>,
/// and takes an <see cref="IsolateThread"/> as its first argument.
/// </summary>
internal sealed class Isolate
{
    /// <summary>
    /// The program name passed as <c>argv[0]</c> of the isolate arguments, which the isolate skips.
    /// </summary>
    private const string ProgramName = "DxFeed.Graal.Net";

    /// <summary>
    /// The version of <c>graal_create_isolate_params_t</c> declared by the <c>graal_isolate.h</c> of the SDK.
    /// </summary>
    private const int ParamsVersion = 5;

    /// <summary>
    /// The older version of <c>graal_create_isolate_params_t</c>, tried when the library refuses
    /// <see cref="ParamsVersion"/>: some libraries are built with an older GraalVM that knows only version 4.
    /// </summary>
    private const int ParamsFallbackVersion = 4;

    /// <summary>
    /// Prefix used to search for properties in environment variables.
    /// </summary>
    private static readonly string ENV_PREFIX = "DXFEED_";

    /// <summary>
    /// Defines path to a file with system properties.
    /// When the path to this properties file not provided,
    /// the file "dxfeed.system.properties" loaded from current runtime directory.
    /// It means that the corresponding file can be placed into the current directory with any need
    /// to specify additional properties.
    /// </summary>
    private static readonly string DXFEED_SYSTEM_PROPERTIES = "dxfeed.system.properties";

    /// <summary>
    /// Guards the creation of the isolate: <see cref="_instance"/>, <see cref="_creationFailure"/>,
    /// <see cref="_arguments"/> and <see cref="_creationStarted"/>.
    /// </summary>
    private static readonly object CreationLock = new();

    /// <summary>
    /// The singleton instance, or <c>null</c> until the isolate is created.
    /// </summary>
    private static volatile Isolate? _instance;

    /// <summary>
    /// The exception of the failed creation, or <c>null</c> if the creation has not failed.
    /// </summary>
    private static Exception? _creationFailure;

    /// <summary>
    /// The isolate arguments to create the isolate with, or <c>null</c> to create it with the defaults.
    /// </summary>
    private static string[]? _arguments;

    /// <summary>
    /// Whether the creation of the isolate has started (successfully or not).
    /// </summary>
    private static bool _creationStarted;

    /// <summary>
    /// Opaque pointer to the runtime data structure for an isolate.
    /// </summary>
    private readonly nint _isolateHandle;

    /// <summary>
    /// Initializes a new instance of the <see cref="Isolate"/> class with the specified isolate handle.
    /// </summary>
    /// <param name="isolateHandle">
    /// The specified isolate handle obtained using <see cref="GraalCreateIsolate"/>.
    /// </param>
    private Isolate(nint isolateHandle) =>
        _isolateHandle = isolateHandle;

    /// <summary>
    /// Gets a default application-wide singleton instance of <see cref="Isolate"/>, created by the first call.
    /// </summary>
    /// <remarks>
    /// A failed creation is not retried: the SDK does not allow a second <c>graal_create_isolate</c> in every build
    /// variant (<c>oracle-g1</c> ends the process), and a failure after the isolate is created would leave a second
    /// isolate behind. The call that creates the isolate throws the exception of the failure; every later call
    /// throws an <see cref="InvalidOperationException"/> with that exception as the inner exception.
    /// </remarks>
    /// <value>Returns singleton instance of <see cref="Isolate"/>.</value>
    /// <exception cref="InvalidOperationException">If the creation of the isolate failed before.</exception>
    public static Isolate Instance =>
        _instance ?? GetOrCreateInstance();

    /// <summary>
    /// Gets the <see cref="IsolateThread"/> associated with the <see cref="Isolate"/> singleton
    /// and attached to the current managed thread.
    /// The <see cref="IsolateThread"/> is a thread-local data structure.
    /// Therefore, the <see cref="IsolateThread"/> must not be shared between threads.
    /// The resulting isolate can be passed into native function (with implicit conversion).
    /// It's the same as <see cref="IsolateThread"/>.<see cref="IsolateThread.CurrentThread"/>.
    /// </summary>
    /// <value>The <see cref="IsolateThread"/>.</value>
    public static IsolateThread CurrentThread =>
        IsolateThread.CurrentThread;

    /// <summary>
    /// Implicit conversions operator to pass <see cref="Isolate"/> to native calls.
    /// Simplifies interaction with native code.
    /// </summary>
    /// <param name="value">The <see cref="Isolate"/> value.</param>
    /// <returns>Returns isolate handle.</returns>
    public static implicit operator nint(Isolate value) =>
        value._isolateHandle;

    /// <summary>
    /// Sets the isolate arguments that the isolate is created with.
    /// </summary>
    /// <param name="arguments">The arguments without the program name; the array is copied.</param>
    /// <exception cref="InvalidOperationException">If the creation of the isolate has already started.</exception>
    internal static void SetArguments(string[] arguments)
    {
        lock (CreationLock)
        {
            if (_creationStarted)
            {
                throw new InvalidOperationException(
                    "The isolate arguments must be set before the isolate is created: " +
                    "before the first call to the API. A failed creation is not retried.");
            }

            _arguments = (string[])arguments.Clone();
        }
    }

    /// <summary>
    /// Creates the isolate once, or throws if its creation has failed before or is in progress on this thread.
    /// </summary>
    /// <returns>The instance.</returns>
    private static Isolate GetOrCreateInstance()
    {
        lock (CreationLock)
        {
            if (_instance != null)
            {
                return _instance;
            }

            if (_creationFailure != null)
            {
                throw new InvalidOperationException(
                    "The isolate could not be created, and its creation is not retried: " +
                    "see the inner exception for the first failure.",
                    _creationFailure);
            }

            if (_creationStarted)
            {
                // The lock is reentrant: the creation itself asked for the isolate.
                throw new InvalidOperationException("The isolate is used while it is being created.");
            }

            _creationStarted = true;
            try
            {
                _instance = CreateIsolate(_arguments);
                SdkShutdown.ShutdownOnDomainUnload();
                return _instance;
            }
            catch (Exception e)
            {
                _creationFailure = e;
                throw;
            }
        }
    }

    /// <summary>
    /// Creates a new <see cref="Isolate"/> and sets specified system properties.
    /// System properties will be retrieved either from the corresponding file or from environment variables.
    /// </summary>
    /// <param name="arguments">The isolate arguments, or <c>null</c> for the defaults.</param>
    /// <returns>Returns <see cref="Isolate"/>.</returns>
    private static Isolate CreateIsolate(string[]? arguments)
    {
        var param = arguments == null ? 0 : AllocateParams(arguments);
        var result = GraalCreateIsolate(param, out var isolate, out var thread);
        if (param != 0 && result == GraalErrorCode.UnsupportedIsolateParametersVersion)
        {
            Marshal.WriteInt32(param, ParamsFallbackVersion); // version is the first field
            result = GraalCreateIsolate(param, out isolate, out thread);
        }

        ErrorCheck.SafeCall(result);

        // graal_create_isolate attached the current thread; it detaches on exit like a thread attached later.
        // If that cannot be set up, the thread stays attached, but the isolate is still created.
        try
        {
            IsolateThread.DetachOnThreadExit(thread);
        }
        catch (Exception e)
        {
            Log.Error("Exception in Isolate when setting the creating thread to detach on exit", e);
        }

        var propsFile = Environment.GetEnvironmentVariable($"{ENV_PREFIX}{DXFEED_SYSTEM_PROPERTIES}")
                        ?? $"{DXFEED_SYSTEM_PROPERTIES}";
        var props = new ConfigurationBuilder()
            .AddIniFile(propsFile, true)
            .AddEnvironmentVariables(ENV_PREFIX) // overrides ini-file properties
            .Build();
        foreach (var kvp in props.AsEnumerable())
        {
            SystemProperty.SetProperty(thread, kvp.Key, kvp.Value ?? string.Empty);
        }

        return new Isolate(isolate);
    }

    /// <summary>
    /// Allocates <c>graal_create_isolate_params_t</c> of <see cref="ParamsVersion"/> with the given isolate arguments.
    /// The structure and the strings are never freed: the isolate is created once per process.
    /// </summary>
    /// <param name="arguments">The arguments without the program name.</param>
    /// <returns>The pointer to the structure.</returns>
    private static nint AllocateParams(string[] arguments)
    {
        var argv = Marshal.AllocHGlobal(IntPtr.Size * (arguments.Length + 1));
        Marshal.WriteIntPtr(argv, 0, GlossaryNative.ToUtf8(ProgramName, nameof(arguments)));
        for (var i = 0; i < arguments.Length; ++i)
        {
            Marshal.WriteIntPtr(argv, IntPtr.Size * (i + 1), GlossaryNative.ToUtf8(arguments[i], nameof(arguments)));
        }

        var param = new CreateIsolateParams
        {
            Version = ParamsVersion,
            Argc = arguments.Length + 1,
            Argv = argv,
            IgnoreUnrecognizedArgs = 0,
        };
        var ptr = Marshal.AllocHGlobal(Marshal.SizeOf<CreateIsolateParams>());
        Marshal.StructureToPtr(param, ptr, false);
        return ptr;
    }

    /// <summary>
    /// Create a new isolate, considering the passed parameters (which may be NULL).
    /// On success, the current thread is attached to the created isolate, and the
    /// address of the isolate and the isolate thread are written to the passed pointers
    /// if they are not NULL.
    /// </summary>
    /// <param name="param">The specified parameters.</param>
    /// <param name="isolate">The created isolate.</param>
    /// <param name="isolateThread">The created and attached isolate thread.</param>
    /// <returns>Returns 0 on success, or a non-zero value on failure.</returns>
    [DllImport(
        ImportInfo.DllName,
        CallingConvention = CallingConvention.Cdecl,
        CharSet = CharSet.Ansi,
        ExactSpelling = true,
        EntryPoint = "graal_create_isolate")]
    private static extern GraalErrorCode GraalCreateIsolate(
        nint param,
        out nint isolate,
        out nint isolateThread);

    /// <summary>
    /// The parameters of <c>graal_create_isolate</c>: <c>graal_create_isolate_params_t</c> of <c>graal_isolate.h</c>.
    /// The isolate reads only the fields of the given <see cref="Version"/>.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct CreateIsolateParams
    {
        /// <summary>The version of the structure.</summary>
        public int Version;

        /// <summary>The size of the virtual address space to reserve for the heap (0: the default).</summary>
        public nuint ReservedAddressSpaceSize;

        /// <summary>Internal: the path of an auxiliary image (0).</summary>
        public nint AuxiliaryImagePath;

        /// <summary>Internal: the bytes reserved for an auxiliary image (0).</summary>
        public nuint AuxiliaryImageReservedSpaceSize;

        /// <summary>The number of the strings in <see cref="Argv"/>, including <c>argv[0]</c>.</summary>
        public int Argc;

        /// <summary>The isolate arguments, parsed like a command line; <c>argv[0]</c> is skipped.</summary>
        public nint Argv;

        /// <summary>Internal: the protection key of the isolate (0).</summary>
        public int Pkey;

        /// <summary>1: unknown options are ignored instead of failing the creation.</summary>
        public byte IgnoreUnrecognizedArgs;

        /// <summary>Internal (0).</summary>
        public byte Reserved4;

        /// <summary>Internal (0), since version 5.</summary>
        public byte Reserved5;
    }
}
