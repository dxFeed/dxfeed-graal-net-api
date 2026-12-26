// <copyright file="SdkShutdown.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using DxFeed.Graal.Net.Native;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Promise;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net;

/// <summary>
/// The graceful shutdown of the native library: stops its callbacks, closes all its endpoints and connections and waits
/// for them, so that the application can release its objects and exit without a callback running into them.
/// </summary>
/// <remarks>
/// <para>
/// The recommended sequence at the end of the application:
/// </para>
/// <list type="number">
/// <item><description>
/// <see cref="Shutdown()"/>. After it returns, no listener is called and no call of a listener is in progress, and
/// every poll of an <see cref="Api.EventQueue"/> returns <c>null</c> at once, so the polling threads end.
/// </description></item>
/// <item><description>
/// Dispose the remaining objects (endpoints, subscriptions, models, event queues) as usual: they stay valid.
/// </description></item>
/// <item><description>
/// Exit the process. The isolate of the native library is never torn down: it is a singleton of the process (on
/// .NET Framework, of the application domain).
/// </description></item>
/// </list>
/// <para>
/// On .NET Framework an application domain that uses the API may be unloaded while the process lives on. Every domain
/// has an isolate of its own, with its own endpoints, listeners and logging listener. When a domain other than the
/// default one is unloaded, the library calls <see cref="Shutdown()"/> for the isolate of that domain, so that no
/// callback runs into the unloaded domain; the other domains are not affected, and a new domain can use the API. The
/// unload waits for the shutdown without a limit, so do not unload a domain from a listener, and do not block in one.
/// The isolate itself stays in the memory until the process exits. To bound the wait, call
/// <see cref="Shutdown(TimeSpan)"/> first and unload the domain only if it returns <c>true</c>: after <c>false</c> the
/// unload waits for the shutdown that is still running.
/// </para>
/// <para>
/// Call the methods of this class in a normal context of the application: not from a listener or another callback of
/// the library (the call may wait for that callback forever), not while holding a lock that a listener may take, and
/// not from a handler of <see cref="AppDomain.ProcessExit"/> (the runtime gives it little time and may run it while the
/// threads of the application are stopping).
/// </para>
/// <para>
/// A call from a thread of the native library throws <see cref="InvalidOperationException"/> where the library can tell
/// its threads from the threads of the application. It cannot on .NET 9 and later when the API does not find
/// <c>graal_detach_thread</c> in the native library (an application that loads the library through its own resolver),
/// and then such a call may wait forever. A listener of an endpoint with an
/// <see cref="Native.Executors.InPlaceExecutor"/> runs on a thread of the application, so such a call is not detected;
/// the library may also run that listener on the thread that calls <see cref="Shutdown()"/> while it waits for the
/// endpoint.
/// </para>
/// <para>
/// One native call of this class runs at a time: a call waits for the one in progress, also for a shutdown that
/// <see cref="Shutdown(TimeSpan)"/> left running when its timeout expired.
/// </para>
/// </remarks>
public static class SdkShutdown
{
    private const string ShutdownSinceVersion = "3.12.0";

    /// <summary>
    /// Lets one native call of this class run at a time.
    /// </summary>
    private static readonly SemaphoreSlim NativeCall = new(1, 1);

    private static volatile bool _isShutdown;

    /// <summary>
    /// Gets a value indicating whether the shutdown of a <see cref="Shutdown()"/> call has started in the native
    /// library (it stays <c>true</c> if the call fails or its timeout expires): once it is <c>true</c>, listeners
    /// added afterwards are never called and event queues created afterwards are closed from the start.
    /// </summary>
    public static bool IsShutdown =>
        _isShutdown;

    /// <summary>
    /// Stops the calls of all the listeners of the native library, then closes all the endpoints (the default ones of
    /// <see cref="Api.DXEndpoint.GetInstance()"/> too) and instrument profile connections and waits until the endpoints
    /// are terminated.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The call waits for the calls of the listeners in progress and for the endpoints without a limit; see
    /// <see cref="Shutdown(TimeSpan)"/> to bound the wait. It closes the event queues: their polls return <c>null</c>.
    /// </para>
    /// <para>
    /// The shutdown cannot be undone. The listeners added afterwards are never called, the event queues created
    /// afterwards are closed from the start, and the endpoints created afterwards are not closed by it. A second call
    /// is allowed: it closes the endpoints, the event queues and the connections created since the previous one, and
    /// returns at once when there is nothing to close.
    /// </para>
    /// <para>
    /// The requests that are not complete yet (the tasks of <see cref="Api.DXFeed"/> and
    /// <see cref="Api.HistoryEndpoint"/> requests) are cancelled first:
    /// their tasks fail with a <see cref="JavaException"/>, so a listener that waits for such a task does not hold the
    /// shutdown. So do the requests made afterwards, unless their result is available at once.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">If the call is made from a thread of the native library, where that
    /// can be detected (see the remarks of the class).
    /// </exception>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.12.0.
    /// </exception>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static void Shutdown()
    {
        RequireNotCallback(nameof(Shutdown));
        NativeCall.Wait();
        try
        {
            CallShutdown();
        }
        finally
        {
            NativeCall.Release();
        }
    }

    /// <summary>
    /// Does what <see cref="Shutdown()"/> does on a thread of its own, and waits for it no longer than the timeout.
    /// </summary>
    /// <remarks>
    /// When the timeout expires, the shutdown keeps running on its thread, which ends with the process if the shutdown
    /// never completes. Until it completes, a listener may still be in a call, so the state that the listeners use
    /// must stay valid; the process may exit, though. A later call waits for the running one before it starts.
    /// </remarks>
    /// <param name="timeout">How long to wait: <see cref="Timeout.InfiniteTimeSpan"/> waits without a limit.</param>
    /// <returns><c>true</c> if the shutdown completed in time; <c>false</c> if the timeout expired first.</returns>
    /// <exception cref="ArgumentOutOfRangeException">If <paramref name="timeout"/> is negative and is not
    /// <see cref="Timeout.InfiniteTimeSpan"/>, or exceeds <see cref="int.MaxValue"/> milliseconds.</exception>
    /// <exception cref="InvalidOperationException">If the call is made from a thread of the native library, where that
    /// can be detected (see the remarks of the class).
    /// </exception>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.12.0.
    /// </exception>
    /// <exception cref="JavaException">If the native call failed in time.</exception>
    public static bool Shutdown(TimeSpan timeout)
    {
        if ((timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan) ||
            timeout.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timeout),
                timeout,
                "The timeout must not be negative, except Timeout.InfiniteTimeSpan, and must not exceed int.MaxValue milliseconds.");
        }

        RequireNotCallback(nameof(Shutdown));
        var stopwatch = Stopwatch.StartNew();
        if (!NativeCall.Wait(timeout))
        {
            return false;
        }

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                CallShutdown();
            }
            catch (Exception e)
            {
                failure = e;
            }
            finally
            {
                NativeCall.Release();
            }
        })
        {
            IsBackground = true,
            Name = "SdkShutdown",
        };
        try
        {
            thread.Start();
        }
        catch (Exception)
        {
            NativeCall.Release();
            throw;
        }

        var remaining = timeout == Timeout.InfiniteTimeSpan
            ? Timeout.InfiniteTimeSpan
            : TimeSpan.FromTicks(Math.Max(0, (timeout - stopwatch.Elapsed).Ticks));
        if (!thread.Join(remaining))
        {
            return false;
        }

        if (failure != null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return true;
    }

    /// <summary>
    /// Closes all the endpoints (the default ones of <see cref="Api.DXEndpoint.GetInstance()"/> too) and instrument
    /// profile connections and waits until the endpoints are terminated, without stopping the listeners: they are
    /// called while the endpoints close.
    /// </summary>
    /// <remarks>
    /// The call waits without a limit and does not close the endpoints created after it; the objects stay valid and are
    /// disposed as usual. <see cref="Shutdown()"/> calls it after it has stopped the listeners.
    /// </remarks>
    /// <exception cref="InvalidOperationException">If the call is made from a thread of the native library, where that
    /// can be detected (see the remarks of the class).
    /// </exception>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.12.0.
    /// </exception>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static void CloseAllAndAwaitTermination()
    {
        RequireNotCallback(nameof(CloseAllAndAwaitTermination));
        NativeCall.Wait();
        try
        {
            Call(Import.CloseAllAndAwaitTermination);
        }
        finally
        {
            NativeCall.Release();
        }
    }

    /// <summary>
    /// Shuts the native library down when the current application domain is unloaded: a callback into an unloaded
    /// domain fails the process. The isolate belongs to this domain, so the others are not affected.
    /// Does nothing for the default domain, which is never unloaded: the only one of .NET Core and .NET.
    /// </summary>
    internal static void ShutdownOnDomainUnload()
    {
        var domain = AppDomain.CurrentDomain;
        if (!domain.IsDefaultAppDomain())
        {
            domain.DomainUnload += OnDomainUnload;
        }
    }

    private static void OnDomainUnload(object? sender, EventArgs args)
    {
        try
        {
            NativeCall.Wait();
            try
            {
                CallShutdown();
            }
            finally
            {
                NativeCall.Release();
            }
        }
        catch (Exception e)
        {
            Log.Error("Exception when the native library is shut down on the unload of the application domain", e);
        }
    }

    private static void CallShutdown()
    {
        _isShutdown = true;
        PromiseNative.StopAndCompletePending(Isolate.CurrentThread);
        try
        {
            Call(Import.Shutdown);
        }
        catch (NotSupportedException)
        {
            _isShutdown = false;
            throw;
        }
    }

    private static void Call(Func<nint, int> function)
    {
        nint thread = Isolate.CurrentThread;
        int status;
        try
        {
            status = function(thread);
        }
        catch (EntryPointNotFoundException e)
        {
            throw new NotSupportedException(
                $"The loaded native library has no graceful shutdown: Graal Native SDK {ShutdownSinceVersion} or later is needed.",
                e);
        }

        ErrorCheck.SafeCallOnThread(thread, status);
    }

    private static void RequireNotCallback(string method)
    {
        if (IsolateThread.IsCurrentThreadOfIsolate())
        {
            throw new InvalidOperationException(
                $"SdkShutdown.{method} is called from a callback of the native library, where it may wait for that callback forever: call it from a thread of the application.");
        }
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_shutdown")]
        public static extern int Shutdown(nint thread);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_system_close_all_and_await_termination")]
        public static extern int CloseAllAndAwaitTermination(nint thread);
    }
}
