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
/// Exit the process. The isolate of the native library is never torn down: it is a singleton of the process.
/// </description></item>
/// </list>
/// <para>
/// Call the methods of this class in a normal context of the application: not from a listener or another callback of
/// the library (the call may wait for that callback forever), and not while holding a lock that a listener may take.
/// A call from a thread of the native library throws <see cref="InvalidOperationException"/>. A listener of an endpoint
/// with an <see cref="Native.Executors.InPlaceExecutor"/> runs on a thread of the application, so such a call is not detected; the
/// library may also run that listener on the thread that calls <see cref="Shutdown()"/> while it waits for the
/// endpoint. Do not call them from a handler of <see cref="AppDomain.ProcessExit"/> either: the runtime gives it little
/// time and may run it while the threads of the application are stopping.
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
    /// Gets a value indicating whether a <see cref="Shutdown()"/> call has started: once it is <c>true</c>, listeners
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
    /// The handlers of promises (such as the tasks of <see cref="Api.DXFeed"/> requests) are not listeners: a promise
    /// that completes after the call still completes its task.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">If the call is made from a callback of the native library.
    /// </exception>
    /// <exception cref="NotSupportedException">If the native library is older than Graal Native SDK 3.12.0.
    /// </exception>
    /// <exception cref="JavaException">If the native call failed.</exception>
    public static void Shutdown()
    {
        RequireNotCallback(nameof(Shutdown));
        _isShutdown = true;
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
    /// <exception cref="InvalidOperationException">If the call is made from a callback of the native library.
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
        _isShutdown = true;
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
    /// <exception cref="InvalidOperationException">If the call is made from a callback of the native library.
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

    private static void CallShutdown() =>
        Call(Import.Shutdown);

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
