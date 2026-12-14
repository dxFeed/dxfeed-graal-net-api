// <copyright file="LogEntry.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Globalization;
using System.Text;

namespace DxFeed.Graal.Net;

/// <summary>
/// One message of the log that <see cref="Logging.SetListener"/> delivers: a message of the native library or of the
/// library itself (its <see cref="LoggerName"/> is <see cref="Logging.LibraryLoggerName"/>).
/// <para>
/// An entry never carries the message of an exception, only its class name and stack frames, since the message of an
/// exception may quote a token, a password or the data of the application. The texts that come from the native
/// library (the message, the names and the frames) pass the credential masker of the library: the user information of
/// an address (<c>scheme://user:password@host</c>) and the values of the keys such as <c>login</c>, <c>user</c>,
/// <c>password</c> or <c>token</c> are replaced with <c>****</c>; the unmasked text is not available.
/// </para>
/// </summary>
public sealed class LogEntry
{
    internal LogEntry(
        LoggingLevel level,
        DateTimeOffset time,
        string threadName,
        long threadId,
        string loggerName,
        string message,
        string? exceptionClassName,
        string? exceptionStackTrace)
    {
        Level = level;
        Time = time;
        ThreadName = threadName;
        ThreadId = threadId;
        LoggerName = loggerName;
        Message = message;
        ExceptionClassName = exceptionClassName;
        ExceptionStackTrace = exceptionStackTrace;
    }

    /// <summary>
    /// Gets the level of the message: from <see cref="LoggingLevel.Trace"/> to <see cref="LoggingLevel.Error"/>.
    /// </summary>
    public LoggingLevel Level { get; }

    /// <summary>
    /// Gets the time of the message, in UTC.
    /// </summary>
    public DateTimeOffset Time { get; }

    /// <summary>
    /// Gets the name of the thread that logged the message: a Java thread of the native library or a .NET thread;
    /// empty if the thread has no name.
    /// </summary>
    public string ThreadName { get; }

    /// <summary>
    /// Gets the identifier of the thread that logged the message: the Java thread identifier for a message of the
    /// native library, the managed thread identifier for a message of the library itself.
    /// </summary>
    public long ThreadId { get; }

    /// <summary>
    /// Gets the name of the logger: the Java logger of the native library, such as
    /// <c>com.devexperts.qd.qtp.socket.ClientSocketConnector</c>, or <see cref="Logging.LibraryLoggerName"/>;
    /// empty if the logger has no name.
    /// </summary>
    public string LoggerName { get; }

    /// <summary>
    /// Gets the text of the message, without the time, the level, the thread and the exception.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Gets the class name of the exception logged with the message (a Java class name for a message of the native
    /// library, a .NET full type name for a message of the library itself), or <c>null</c> if there is none.
    /// </summary>
    public string? ExceptionClassName { get; }

    /// <summary>
    /// Gets the stack frames of the exception logged with the message, one per line, without the messages of the
    /// exception and of its causes (a cause is shown by its class name), or <c>null</c> if there is no exception.
    /// </summary>
    public string? ExceptionStackTrace { get; }

    /// <summary>
    /// Formats the entry as one line: the time, the level, the thread, the logger and the message; the class name and
    /// the frames of the exception follow on the next lines.
    /// </summary>
    /// <returns>The text of the entry.</returns>
    public override string ToString()
    {
        var text = new StringBuilder()
            .Append(Time.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(' ').Append(Level)
            .Append(" [").Append(ThreadName).Append("] ")
            .Append(LoggerName).Append(" - ").Append(Message);
        if (ExceptionClassName != null || ExceptionStackTrace != null)
        {
            text.Append(Environment.NewLine).Append(ExceptionClassName);
            if (!string.IsNullOrEmpty(ExceptionStackTrace))
            {
                text.Append(Environment.NewLine).Append(ExceptionStackTrace);
            }
        }

        return text.ToString();
    }
}
