// <copyright file="Logging.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Graal;
using DxFeed.Graal.Net.Native.Logging;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net;

/// <summary>
/// The log of the library: the messages of the native library (QD) and the failures of the library itself that cannot
/// be thrown to a caller, such as an exception of a user callback.
/// <para>
/// By default the native library writes its log to the console (or to the files of the system properties
/// <c>log.file</c> and <c>err.file</c>, see <see cref="SystemProperty"/>) at the level of the system property
/// <c>log.level</c> (<c>INFO</c> by default), and the library writes its own failures to <see cref="Console.Error"/>.
/// <see cref="SetListener"/> brings both to one .NET callback instead, for example to pass them to
/// <c>Microsoft.Extensions.Logging</c> or Serilog; <see cref="SetLevel"/> changes the level at run time.
/// An application that calls nothing here sees no change.
/// </para>
/// <para>
/// No entry carries the message of an exception or an unmasked credential: see <see cref="LogEntry"/>.
/// </para>
/// </summary>
public static class Logging
{
    /// <summary>
    /// The <see cref="LogEntry.LoggerName"/> of the messages of the library itself.
    /// </summary>
    public const string LibraryLoggerName = Log.LoggerName;

    private static readonly object SyncRoot = new();
    private static bool listenerSet;

    /// <summary>
    /// Sets the level of the log: the messages below it are dropped. It applies to the listener of
    /// <see cref="SetListener"/> once one is set, otherwise to the console or the log file (<c>log.file</c>), and to the
    /// messages of the library itself. It can be called at any time; the last call wins.
    /// With the listener set, a level below <see cref="LoggingLevel.Info"/> also makes the native library create the
    /// more verbose messages.
    /// </summary>
    /// <param name="level">The level; <see cref="LoggingLevel.Off"/> turns the log off.</param>
    /// <exception cref="ArgumentOutOfRangeException">The level is not one of <see cref="LoggingLevel"/>.</exception>
    /// <exception cref="JavaException">The native library failed to set the level.</exception>
    public static void SetLevel(LoggingLevel level)
    {
        CheckLevel(level);
        LoggingNative.SetLogLevel(Isolate.CurrentThread, level);
        Log.Level = level;
    }

    /// <summary>
    /// Sets the level of the err file of the native library (the system property <c>err.file</c>; its default level
    /// is <see cref="LoggingLevel.Warn"/>). Without the err file, or with the listener of <see cref="SetListener"/>
    /// set, it does nothing.
    /// </summary>
    /// <param name="level">The level; <see cref="LoggingLevel.Off"/> turns the err file off.</param>
    /// <exception cref="ArgumentOutOfRangeException">The level is not one of <see cref="LoggingLevel"/>.</exception>
    /// <exception cref="JavaException">The native library failed to set the level.</exception>
    public static void SetErrLevel(LoggingLevel level)
    {
        CheckLevel(level);
        LoggingNative.SetErrLevel(Isolate.CurrentThread, level);
    }

    /// <summary>
    /// Sets the listener that receives the log: the messages of the native library and of the library itself. From
    /// then on the native library writes nothing to the console or to the log files, and the library writes nothing
    /// to <see cref="Console.Error"/>.
    /// <para>
    /// The listener is set once per process (on .NET Framework, per application domain) and cannot be removed or
    /// replaced: the native library allows one listener. Set it before the first use of the API, so that the messages of the start reach it too. The level of
    /// the messages is that of the system property <c>log.level</c> (<c>INFO</c> by default) until
    /// <see cref="SetLevel"/> is called.
    /// </para>
    /// <para>
    /// The listener is called on the thread that logs, a thread of the native library or of the application, and may
    /// be called on several threads at once, so it must be thread-safe. A thread of the native library waits for it,
    /// so it should return quickly and should not block. A message logged by the listener itself, directly or through
    /// a call of the API, is dropped. An exception of the listener is written to <see cref="Console.Error"/> by its
    /// type and frames and does not stop the log.
    /// </para>
    /// </summary>
    /// <param name="listener">The listener.</param>
    /// <exception cref="ArgumentNullException">The listener is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">A listener is already set.</exception>
    /// <exception cref="JavaException">The native library failed to install the listener.</exception>
    public static void SetListener(Action<LogEntry> listener)
    {
        if (listener == null)
        {
            throw new ArgumentNullException(nameof(listener));
        }

        lock (SyncRoot)
        {
            if (listenerSet)
            {
                throw new InvalidOperationException("The logging listener is already set; it cannot be replaced.");
            }

            // Set first: the native listener gives the messages to it as soon as it is installed.
            Log.Listener = listener;
            try
            {
                LoggingNative.Install(Isolate.CurrentThread);
            }
            catch (Exception)
            {
                Log.Listener = null;
                throw;
            }

            listenerSet = true;
        }
    }

    private static void CheckLevel(LoggingLevel level)
    {
        if (level is < LoggingLevel.All or > LoggingLevel.Off)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown logging level.");
        }
    }
}
