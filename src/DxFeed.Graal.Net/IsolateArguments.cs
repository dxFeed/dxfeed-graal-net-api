// <copyright file="IsolateArguments.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Native.Glossary;
using DxFeed.Graal.Net.Native.Graal;

namespace DxFeed.Graal.Net;

/// <summary>
/// The arguments that the Graal isolate running the API is created with, such as the heap size.
/// <para>
/// The API creates the isolate on its first call, so the arguments must be set before any other call to the API.
/// A call that only reads, such as <see cref="SdkVersion.Get"/>, creates the isolate too: call it right after
/// <see cref="Set"/> to see at a chosen point whether the isolate accepts the arguments.
/// </para>
/// </summary>
public static class IsolateArguments
{
    /// <summary>
    /// Sets the arguments that the isolate will be created with, replacing the ones set before.
    /// <para>
    /// The arguments are parsed like the command line of a native executable:
    /// </para>
    /// <ul>
    /// <li><c>-D&lt;name&gt;=&lt;value&gt;</c> sets a system property, as
    /// <see cref="SystemProperty.SetProperty(string, string)"/> does after the creation;</li>
    /// <li><c>-Xmx&lt;size&gt;</c>, <c>-Xms&lt;size&gt;</c>, <c>-Xmn&lt;size&gt;</c> set the maximum, the initial and the
    /// young generation sizes of the heap (<c>64m</c>, <c>1g</c>);</li>
    /// <li><c>-Xss&lt;size&gt;</c> sets the stack size of the threads that the isolate starts;</li>
    /// <li><c>-XX:&lt;option&gt;=&lt;value&gt;</c>, <c>-XX:+&lt;option&gt;</c>, <c>-XX:-&lt;option&gt;</c> set the
    /// runtime options of the isolate.</li>
    /// </ul>
    /// <para>
    /// An unknown <c>-XX:</c> option or a wrong value fails the creation: the library prints the reason to the standard
    /// error, and the call that creates the isolate throws <see cref="Native.ErrorHandling.GraalException"/> with
    /// <see cref="Native.ErrorHandling.GraalErrorCode.ArgumentParsingFailed"/>. The creation is not retried: every later
    /// call to the API throws <see cref="InvalidOperationException"/> with that exception as the
    /// <see cref="Exception.InnerException"/>. The other arguments are not checked.
    /// </para>
    /// <para>
    /// The native package built with the G1 garbage collector (<c>DxFeed.Graal.Native.Oracle.G1</c>) does not throw for a
    /// wrong value of an option that the G1 garbage collector reads when the isolate is created: <c>-Xmx</c>,
    /// <c>-Xms</c>, <c>-Xmn</c>, <c>-XX:MaxHeapSize</c>, <c>-XX:MinHeapSize</c>, <c>-XX:MaxNewSize</c>,
    /// <c>-XX:MaxRAM</c>, <c>-XX:MaxRAMPercentage</c>, <c>-XX:ReservedAddressSpaceSize</c>,
    /// <c>-XX:ParallelGCThreads</c>, <c>-XX:ConcGCThreads</c>, <c>-XX:MaxGCPauseMillis</c>. For such a value (such as
    /// <c>-Xmx64q</c>), or for a maximum heap larger than the address space, the runtime prints one line to the standard
    /// error (<c>Error while parsing '-Xmx64q'</c>) and ends the process with the exit code 1. A caller that uses that
    /// package must check these values (sizes, thread counts, percentages) before the first call to the API.
    /// </para>
    /// </summary>
    /// <param name="arguments">The arguments, without the program name; the array is copied.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="arguments"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">If an argument is <c>null</c> or contains a NUL character.</exception>
    /// <exception cref="InvalidOperationException">If the isolate has already been created, or its creation has
    /// failed: the API has already been called.</exception>
    public static void Set(params string[] arguments)
    {
        if (arguments == null)
        {
            throw new ArgumentNullException(nameof(arguments));
        }

        foreach (var argument in arguments)
        {
            if (argument == null)
            {
                throw new ArgumentException("An isolate argument must not be null.", nameof(arguments));
            }

            if (GlossaryNative.HasNul(argument))
            {
                throw new ArgumentException("An isolate argument must not contain a NUL character.", nameof(arguments));
            }
        }

        Isolate.SetArguments(arguments);
    }
}
