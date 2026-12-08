// <copyright file="AppDomainUnload.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

#if NETFRAMEWORK
using System.Runtime.InteropServices;
#endif

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// .NET Framework only: the API runs in an application domain of its own, as the tests do under a test host, the
/// domain is unloaded, and then a thread that the API attached exits. A thread exit callback that is managed code
/// of the unloaded domain fails the process with <c>AppDomainUnloadedException</c>, so the scenario runs in this
/// child process. It prints <c>threadExitedAfterUnload=True</c> and exits with 0 when the process survives.
/// On other runtimes it prints <c>skipped=True</c> and exits with 0.
/// </summary>
internal static class AppDomainUnload
{
    /// <summary>
    /// The first argument of the command line that selects this scenario.
    /// </summary>
    public const string Option = "--appdomain-unload";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Runs the scenario.
    /// </summary>
    /// <returns>The exit code: 0 when the process survives.</returns>
    public static int Run()
    {
#if NETFRAMEWORK
        var domain = AppDomain.CreateDomain("api", null, AppDomain.CurrentDomain.SetupInformation);
        var api = (Api)domain.CreateInstanceAndUnwrap(typeof(Api).Assembly.FullName, typeof(Api).FullName);

        // The main thread creates the isolate, so the thread below is attached by graal_attach_thread.
        _ = api.Call();

        using var called = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var threadId = 0;
        var thread = new Thread(() =>
        {
            threadId = GetCurrentThreadId();
            _ = api.Call();
            called.Set();
            release.Wait();
        });
        thread.Start();
        if (!called.Wait(Timeout))
        {
            throw new TimeoutException("The thread did not call the API");
        }

        // The thread exit callbacks run while the operating system ends the thread, which may be after Join returns:
        // wait for the thread object of the operating system, which is signaled after them.
        var handle = OpenThread(Synchronize, false, threadId);
        if (handle == 0)
        {
            throw new InvalidOperationException("OpenThread failed: " + Marshal.GetLastWin32Error());
        }

        try
        {
            AppDomain.Unload(domain);
            release.Set();
            thread.Join();
            if (WaitForSingleObject(handle, (int)Timeout.TotalMilliseconds) != 0)
            {
                throw new TimeoutException("The thread did not end");
            }
        }
        finally
        {
            CloseHandle(handle);
        }

        Console.WriteLine("threadExitedAfterUnload=True");
#else
        Console.WriteLine("skipped=True");
#endif
        return 0;
    }

#if NETFRAMEWORK
    private const int Synchronize = 0x00100000;

    [DllImport("kernel32.dll")]
    private static extern int GetCurrentThreadId();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenThread(int desiredAccess, bool inheritHandle, int threadId);

    [DllImport("kernel32.dll")]
    private static extern int WaitForSingleObject(nint handle, int milliseconds);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    /// <summary>
    /// Calls the API in the domain it is created in.
    /// </summary>
    private sealed class Api : MarshalByRefObject
    {
        /// <summary>
        /// Calls the API on the current thread.
        /// </summary>
        /// <returns>The version of the SDK.</returns>
        public string Call() => SdkVersion.Get();
    }
#endif
}
