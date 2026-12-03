// <copyright file="NetTestIsolate.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The isolate options of the tool (<c>-Xmx</c>, <c>-Xms</c>, <c>-Xmn</c>, <c>-Xss</c>, <c>-XX:</c>): their check
/// before the isolate is created and their application at its creation.
/// </summary>
public static class NetTestIsolate
{
    /// <summary>
    /// The exit code of a rejected option.
    /// </summary>
    public const int RejectedExitCode = 2;

    private static readonly string[] SizePrefixes = { "-Xmx", "-Xms", "-Xmn", "-Xss" };

    /// <summary>
    /// Finds the first option with a malformed size. A size of the G1 package of the native library that is wrong
    /// ends the process without an error to report, so such an option must never reach the isolate.
    /// </summary>
    /// <param name="arguments">The isolate options.</param>
    /// <returns>The first option with a malformed size, or null when every size is well-formed.</returns>
    public static string? FindMalformedSize(IReadOnlyList<string> arguments)
    {
        foreach (var argument in arguments)
        {
            foreach (var prefix in SizePrefixes)
            {
                if (argument.StartsWith(prefix, StringComparison.Ordinal) &&
                    !IsSize(argument.AsSpan(prefix.Length)))
                {
                    return argument;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the line that reports a rejected option, the same in every NetTest tool.
    /// </summary>
    /// <param name="arguments">The options passed to the runtime, as given.</param>
    /// <returns>The line without the line break.</returns>
    public static string RejectionLine(IReadOnlyList<string> arguments) =>
        $"{NetTestParser.ToolName}: the isolate rejected one of the options: {string.Join(' ', arguments)}";

    /// <summary>
    /// Sets the options and creates the isolate with them, which only then tells whether it accepts them. Does nothing
    /// without options: the isolate is created at the first call that needs it.
    /// </summary>
    /// <param name="arguments">The isolate options.</param>
    /// <param name="stderr">The standard error, where the rejection line goes.</param>
    /// <param name="create">Sets the options and creates the isolate; null for the library.</param>
    /// <returns>0, or <see cref="RejectedExitCode"/> when the options are rejected.</returns>
    public static int Apply(IReadOnlyList<string> arguments, TextWriter stderr, Action<string[]>? create = null)
    {
        if (arguments.Count == 0)
        {
            return 0;
        }

        // A bad size never reaches the native side, which may end the process on it.
        if (FindMalformedSize(arguments) != null)
        {
            Reject(arguments, stderr);
            return RejectedExitCode;
        }

        try
        {
            (create ?? Create)(Copy(arguments));
            return 0;
        }
        catch (GraalException)
        {
            // An isolate that is created without the options fails with them only because of them (error 22 for an
            // unknown option); the runtime has printed its own message.
            Reject(arguments, stderr);
            return RejectedExitCode;
        }
    }

    // Digits with an optional suffix k, m, g or t of either case: what the isolate takes as a size.
    private static bool IsSize(ReadOnlySpan<char> text)
    {
        if (text.Length > 0 && "kKmMgGtT".Contains(text[^1]))
        {
            text = text[..^1];
        }

        if (text.IsEmpty)
        {
            return false;
        }

        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    private static string[] Copy(IReadOnlyList<string> arguments)
    {
        var copy = new string[arguments.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            copy[i] = arguments[i];
        }

        return copy;
    }

    private static void Create(string[] arguments)
    {
        IsolateArguments.Set(arguments);

        // A call that reads only creates the isolate, and with it the arguments are checked.
        SdkVersion.Get();
    }

    private static void Reject(IReadOnlyList<string> arguments, TextWriter stderr)
    {
        stderr.Write(RejectionLine(arguments) + Environment.NewLine);
        stderr.Flush();
    }
}
