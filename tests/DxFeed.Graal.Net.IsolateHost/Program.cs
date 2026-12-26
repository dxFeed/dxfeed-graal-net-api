// <copyright file="Program.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// Sets the isolate arguments from the command line, creates the isolate with <see cref="SdkVersion.Get"/> and prints
/// the outcome as <c>key=value</c> lines. The argument <c>--then</c> splits the command line into groups that are set
/// one after another, each replacing the one before. The exit code is 0 when the isolate was created
/// (<c>sdkVersion</c> and <c>heapMaxBytes</c>), 3 for a <see cref="GraalException"/> (<c>graalErrorCode</c>,
/// <c>setAfterFailure</c> with the outcome of setting the arguments again and <c>callAfterFailure</c> with the outcome
/// of calling the API again) and 4 for another exception
/// (<c>exception</c>). The first argument <see cref="ThrowingUpdateListener.Option"/>,
/// <see cref="CreatingThreadDetach.Option"/>, <see cref="AppDomainUnload.Option"/>,
/// <see cref="AppDomainUnloadCallbacks.Option"/>,
/// <see cref="GracefulShutdown.Option"/> or <see cref="LoggingListener.Option"/>
/// runs that scenario instead.
/// </summary>
public static class Program
{
    /// <summary>
    /// The entry point.
    /// </summary>
    /// <param name="args">The isolate arguments.</param>
    /// <returns>The exit code.</returns>
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == ThrowingUpdateListener.Option)
        {
            return ThrowingUpdateListener.Run();
        }

        if (args.Length > 0 && args[0] == CreatingThreadDetach.Option)
        {
            return CreatingThreadDetach.Run();
        }

        if (args.Length > 0 && args[0] == AppDomainUnload.Option)
        {
            return AppDomainUnload.Run();
        }

        if (args.Length > 0 && args[0] == AppDomainUnloadCallbacks.Option)
        {
            return AppDomainUnloadCallbacks.Run();
        }

        if (args.Length > 0 && args[0] == GracefulShutdown.Option)
        {
            return GracefulShutdown.Run();
        }

        if (args.Length > 0 && args[0] == LoggingListener.Option)
        {
            return LoggingListener.Run();
        }

        try
        {
            foreach (var group in Groups(args))
            {
                IsolateArguments.Set(group);
            }

            var version = SdkVersion.Get();
            var statistics = RuntimeStatistics.Get();
            Console.WriteLine($"sdkVersion={version}");
            Console.WriteLine($"heapMaxBytes={statistics.HeapMaxBytes}");
            return 0;
        }
        catch (GraalException e)
        {
            Console.WriteLine($"graalErrorCode={(int)e.ErrorCode}");
            Console.WriteLine($"setAfterFailure={SetAgain()}");
            Console.WriteLine($"callAfterFailure={CallAgain(e)}");
            return 3;
        }
        catch (Exception e)
        {
            Console.WriteLine($"exception={e.GetType().FullName}: {e.Message}");
            return 4;
        }
    }

    private static IEnumerable<string[]> Groups(string[] args)
    {
        var group = new List<string>();
        foreach (var arg in args)
        {
            if (arg == "--then")
            {
                yield return group.ToArray();
                group.Clear();
            }
            else
            {
                group.Add(arg);
            }
        }

        yield return group.ToArray();
    }

    /// <summary>
    /// Calls the API again after the failed creation of the isolate.
    /// </summary>
    /// <param name="failure">The exception of the failed creation.</param>
    /// <returns>
    /// <c>created</c> if the second call created the isolate, otherwise the type of the exception, then
    /// <c>/inner=</c> and the type of its inner exception, and <c>/same</c> if that is the exception of the failure.
    /// </returns>
    private static string CallAgain(Exception failure)
    {
        try
        {
            SdkVersion.Get();
            return "created";
        }
        catch (Exception e)
        {
            return e.GetType().FullName +
                   (e.InnerException == null ? string.Empty : "/inner=" + e.InnerException.GetType().FullName) +
                   (ReferenceEquals(e.InnerException, failure) ? "/same" : string.Empty);
        }
    }

    private static string SetAgain()
    {
        try
        {
            IsolateArguments.Set();
            return "accepted";
        }
        catch (Exception e)
        {
            return e.GetType().FullName!;
        }
    }
}
