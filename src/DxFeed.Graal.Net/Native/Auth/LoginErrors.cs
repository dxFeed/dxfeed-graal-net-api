// <copyright file="LoginErrors.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics;
using System.Linq;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Native.Auth;

/// <summary>
/// Reports the errors of the login handlers that cannot be thrown to the caller.
/// The code that makes or fetches tokens may put a token or a password into the message of an exception, so a report
/// carries a fixed phrase, the type name of the exception and its stack frames, never the message,
/// <see cref="Exception.ToString"/> or the Java stack trace as the library prints it, which holds the messages of the
/// causes.
/// </summary>
internal static class LoginErrors
{
    /// <summary>
    /// Writes a line to <see cref="Console.Error"/>: the phrase, the type name of the exception and its stack frames.
    /// It never throws.
    /// </summary>
    /// <param name="phrase">The fixed phrase that tells what failed.</param>
    /// <param name="e">The exception.</param>
    public static void Write(string phrase, Exception e)
    {
        try
        {
            // ToDo Add log entry.
            Console.Error.WriteLine($"{phrase}: {TypeName(e)}{Environment.NewLine}{Frames(e)}");
        }
        catch (Exception)
        {
            // Nothing else can report it.
        }
    }

    /// <summary>
    /// Gets the full type name of the exception, the only text of it that the reports carry.
    /// </summary>
    /// <param name="e">The exception.</param>
    /// <returns>The full name of the type.</returns>
    public static string TypeName(Exception e) =>
        e.GetType().FullName ?? e.GetType().Name;

    /// <summary>
    /// Gets the stack frames of the exception without a message. For a <see cref="JavaException"/> they are its Java
    /// frames, with the class names of its causes but not their messages, and then its .NET frames.
    /// </summary>
    /// <param name="e">The exception.</param>
    /// <returns>The frames, one per line.</returns>
    public static string Frames(Exception e)
    {
        if (e is not JavaException { JavaStackTrace: { } java })
        {
            return e.StackTrace ?? string.Empty;
        }

        // The overridden StackTrace of a JavaException starts with the Java stack trace; this one has the .NET frames.
        var frames = new StackTrace(e, true).ToString();
        var javaFrames = java
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(JavaFrame)
            .Where(line => line != null);
        return string.Join(Environment.NewLine, javaFrames) + Environment.NewLine + frames;
    }

    /// <summary>
    /// Keeps a line of a Java stack trace that has no message: a frame (<c>\tat ...</c>, <c>\t... 5 more</c>) as it
    /// is, the header of a cause or of a suppressed exception cut after its class name, and nothing else, since a line
    /// of any other kind is a line of a message.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The line to keep, or <c>null</c>.</returns>
    private static string? JavaFrame(string line)
    {
        var text = line.TrimStart('\t');
        if (text.Length < line.Length &&
            (text.StartsWith("at ", StringComparison.Ordinal) || text.StartsWith("... ", StringComparison.Ordinal)))
        {
            return line;
        }

        foreach (var header in new[] { "Caused by: ", "Suppressed: " })
        {
            if (text.StartsWith(header, StringComparison.Ordinal))
            {
                // The class name has no spaces; a message follows it after ": ".
                var end = text.IndexOf(' ', header.Length);
                var className = end < 0 ? text : text.Substring(0, end).TrimEnd(':');
                return line.Substring(0, line.Length - text.Length) + className;
            }
        }

        return null;
    }
}
