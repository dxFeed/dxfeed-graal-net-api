// <copyright file="Log.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Utils;

/// <summary>
/// The log of the library itself: the failures that cannot be thrown to a caller, such as an exception of a user
/// callback or of a release of a native resource.
/// <para>
/// A message is a fixed phrase that tells what failed, and the type name and the stack frames of the exception, never
/// its message, <see cref="Exception.ToString"/> or the Java stack trace as the native library prints it, which holds
/// the messages of the causes: the message of an exception may quote a token, a password or the data of the
/// application.
/// </para>
/// <para>
/// A message below the level of <see cref="Logging.SetLevel"/> is dropped. The others go to the listener of
/// <see cref="Logging.SetListener"/> when one is set, otherwise to <see cref="Console.Error"/> as a line with the
/// phrase and the type name, and the frames on the next lines. No method throws.
/// </para>
/// </summary>
internal static class Log
{
    /// <summary>
    /// The logger name of the messages of the library itself.
    /// </summary>
    public const string LoggerName = "DxFeed.Graal.Net";

    [ThreadStatic]
    private static bool delivering;

    private static volatile Action<LogEntry>? listener;
    private static volatile int level = (int)LoggingLevel.All;

    /// <summary>
    /// Gets or sets the listener that receives the messages instead of <see cref="Console.Error"/>, or <c>null</c>.
    /// </summary>
    public static Action<LogEntry>? Listener
    {
        get => listener;
        set => listener = value;
    }

    /// <summary>
    /// Gets or sets the level below which the messages of the library are dropped.
    /// </summary>
    public static LoggingLevel Level
    {
        get => (LoggingLevel)level;
        set => level = (int)value;
    }

    /// <summary>
    /// Logs a failure at the level <see cref="LoggingLevel.Error"/>.
    /// </summary>
    /// <param name="phrase">The fixed phrase that tells what failed.</param>
    /// <param name="e">The exception.</param>
    public static void Error(string phrase, Exception e) =>
        Write(LoggingLevel.Error, phrase, e);

    /// <summary>
    /// Logs a message at the level <see cref="LoggingLevel.Warn"/>.
    /// </summary>
    /// <param name="phrase">The fixed phrase.</param>
    /// <param name="e">The exception, or <c>null</c>.</param>
    public static void Warn(string phrase, Exception? e = null) =>
        Write(LoggingLevel.Warn, phrase, e);

    /// <summary>
    /// Logs a message.
    /// </summary>
    /// <param name="messageLevel">The level of the message, from <see cref="LoggingLevel.Trace"/> to
    /// <see cref="LoggingLevel.Error"/>.</param>
    /// <param name="phrase">The fixed phrase.</param>
    /// <param name="e">The exception, or <c>null</c>.</param>
    public static void Write(LoggingLevel messageLevel, string phrase, Exception? e)
    {
        try
        {
            if (messageLevel < Level || messageLevel >= LoggingLevel.Off)
            {
                return;
            }

            var current = listener;
            if (current == null)
            {
                WriteToConsole(phrase, e);
                return;
            }

            var thread = Thread.CurrentThread;
            Deliver(current, new LogEntry(
                messageLevel,
                DateTimeOffset.UtcNow,
                thread.Name ?? string.Empty,
                thread.ManagedThreadId,
                LoggerName,
                phrase,
                e == null ? null : TypeName(e),
                e == null ? null : Frames(e)));
        }
        catch (Exception)
        {
            // Nothing else can report it.
        }
    }

    /// <summary>
    /// Gives an entry to the listener on the calling thread. An exception of the listener is written to
    /// <see cref="Console.Error"/> by its type and frames; an entry that the listener itself logs, directly or through
    /// the library, is dropped, so that the listener is not entered again on its thread. No lock is held while the
    /// listener runs: a native thread calls it while it holds the logging lock of the native library, and a lock here
    /// could deadlock with a listener that calls the API on another thread.
    /// </summary>
    /// <param name="target">The listener.</param>
    /// <param name="entry">The entry.</param>
    public static void Deliver(Action<LogEntry> target, LogEntry entry)
    {
        if (delivering)
        {
            return;
        }

        delivering = true;
        try
        {
            target(entry);
        }
        catch (Exception e)
        {
            WriteToConsole("Exception in the logging listener", e);
        }
        finally
        {
            delivering = false;
        }
    }

    /// <summary>
    /// Gets the full type name of the exception, the only text of it that the log carries.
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
        return JavaFrames(java) + Environment.NewLine + frames;
    }

    /// <summary>
    /// Keeps the lines of a printed Java stack trace that have no message: the frames (<c>\tat ...</c>,
    /// <c>\t... 5 more</c>) as they are, the headers of the causes and of the suppressed exceptions cut after their
    /// class names, and nothing else, since a line of any other kind is a line of a message.
    /// </summary>
    /// <param name="stackTrace">The printed stack trace.</param>
    /// <returns>The kept lines.</returns>
    public static string JavaFrames(string stackTrace) =>
        string.Join(
            Environment.NewLine,
            stackTrace
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(JavaFrame)
                .Where(line => line != null));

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
                // Only the class name is kept: it ends at the first character that a class name cannot have,
                // such as the ": " before the message.
                var end = header.Length;
                while (end < text.Length && IsClassNameChar(text[end]))
                {
                    end++;
                }

                return line.Substring(0, line.Length - text.Length) + text.Substring(0, end);
            }
        }

        return null;
    }

    private static bool IsClassNameChar(char c) =>
        char.IsLetterOrDigit(c) || c == '.' || c == '$' || c == '_';

    private static void WriteToConsole(string phrase, Exception? e)
    {
        try
        {
#pragma warning disable RS0030 // The one place of the library that writes to the console.
            Console.Error.WriteLine(e == null ? phrase : $"{phrase}: {TypeName(e)}{Environment.NewLine}{Frames(e)}");
#pragma warning restore RS0030
        }
        catch (Exception)
        {
            // Nothing else can report it.
        }
    }
}
