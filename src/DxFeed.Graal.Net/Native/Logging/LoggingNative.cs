// <copyright file="LoggingNative.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.InteropServices;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Native.Interop;
using DxFeed.Graal.Net.Utils;
using static DxFeed.Graal.Net.Native.ErrorHandling.ErrorCheck;

namespace DxFeed.Graal.Net.Native.Logging;

/// <summary>
/// The logging functions of the native library (<c>dxfg_v4_logging_*</c>) and the listener that brings the native log
/// to <see cref="Log"/>.
/// </summary>
internal static class LoggingNative
{
    /// <summary>
    /// The logging implementation of the native library whose handlers the listener and the levels control.
    /// </summary>
    public const string InterceptableLogging = "com.devexperts.logging.InterceptableLogging";

    // Referenced for the life of the process: the installed native listener cannot be removed and calls it.
    private static readonly OnLogDelegate OnLogFunction = OnLog;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void OnLogDelegate(
        nint thread,
        int level,
        long timestamp,
        nint threadName,
        long threadId,
        nint loggerName,
        nint message,
        nint exception,
        nint formattedMessage,
        nint userData);

    /// <summary>
    /// Sets the level of the console or the log file, or of the listener once it is installed.
    /// </summary>
    /// <param name="thread">The isolate thread.</param>
    /// <param name="level">The level.</param>
    public static void SetLogLevel(nint thread, LoggingLevel level) =>
        SafeCall(Import.SetLogLevel(thread, (int)level));

    /// <summary>
    /// Sets the level of the err file.
    /// </summary>
    /// <param name="thread">The isolate thread.</param>
    /// <param name="level">The level.</param>
    public static void SetErrLevel(nint thread, LoggingLevel level) =>
        SafeCall(Import.SetErrLevel(thread, (int)level));

    /// <summary>
    /// Creates the native listener and installs it. The listener gives every message to <see cref="Log.Listener"/>.
    /// It is installed once per process; the caller checks that.
    /// </summary>
    /// <param name="thread">The isolate thread.</param>
    public static void Install(nint thread)
    {
        SystemProperty.SetProperty(thread, "log.className", InterceptableLogging);
        SafeCall(Import.ListenerNew(thread, OnLogFunction, 0, out var handle));
        try
        {
            SafeCall(Import.SetListener(thread, handle));
        }
        catch (Exception)
        {
            // The release does not fail for a valid handle; a failure here leaves nothing to report.
            _ = JavaHandleImport.Release(thread, handle);
            throw;
        }

        // The handle of the installed listener is never released: the release would stop the calls of the listener.
    }

    /// <summary>
    /// Makes an entry of a message of the native library: the texts pass <see cref="Credentials.Hide(string)"/>, and
    /// of the exception only the class name and the frames are kept.
    /// </summary>
    /// <param name="level">The native level.</param>
    /// <param name="timestamp">The time in milliseconds since the Unix epoch.</param>
    /// <param name="threadName">The name of the Java thread, or <c>null</c>.</param>
    /// <param name="threadId">The identifier of the Java thread.</param>
    /// <param name="loggerName">The name of the logger, or <c>null</c>.</param>
    /// <param name="message">The message, or <c>null</c>.</param>
    /// <param name="exceptionClassName">The class name of the exception, or <c>null</c>.</param>
    /// <param name="exceptionStackTrace">The printed stack trace of the exception without its first line, or
    /// <c>null</c>.</param>
    /// <param name="hasException">Whether an exception was logged with the message.</param>
    /// <returns>The entry.</returns>
    public static LogEntry ToEntry(
        int level,
        long timestamp,
        string? threadName,
        long threadId,
        string? loggerName,
        string? message,
        string? exceptionClassName,
        string? exceptionStackTrace,
        bool hasException)
    {
        var entryLevel = level is >= (int)LoggingLevel.Trace and <= (int)LoggingLevel.Error
            ? (LoggingLevel)level
            : LoggingLevel.Error;
        return new LogEntry(
            entryLevel,
            DateTimeOffset.FromUnixTimeMilliseconds(timestamp),
            Credentials.Hide(threadName) ?? string.Empty,
            threadId,
            Credentials.Hide(loggerName) ?? string.Empty,
            Credentials.Hide(message) ?? string.Empty,
            hasException ? Credentials.Hide(exceptionClassName) ?? string.Empty : null,
            hasException ? Credentials.Hide(Log.JavaFrames(exceptionStackTrace ?? string.Empty)) : null);
    }

    private static void OnLog(
        nint thread,
        int level,
        long timestamp,
        nint threadName,
        long threadId,
        nint loggerName,
        nint message,
        nint exception,
        nint formattedMessage,
        nint userData)
    {
        // The formatted message is not read: it has the message of the exception.
        try
        {
            var listener = Log.Listener;
            if (listener == null)
            {
                return;
            }

            string? className = null;
            string? stackTrace = null;
            if (exception != 0)
            {
                // dxfg_exception_t: class_name, message, print_stack_trace, ...; the message is not read.
                className = Utf8StringMarshaler.PtrToStringUTF8(Marshal.ReadIntPtr(exception, 0));
                stackTrace = Utf8StringMarshaler.PtrToStringUTF8(Marshal.ReadIntPtr(exception, 2 * IntPtr.Size));
            }

            var entry = ToEntry(
                level,
                timestamp,
                Utf8StringMarshaler.PtrToStringUTF8(threadName),
                threadId,
                Utf8StringMarshaler.PtrToStringUTF8(loggerName),
                Utf8StringMarshaler.PtrToStringUTF8(message),
                className,
                stackTrace,
                exception != 0);
            Log.Deliver(listener, entry);
        }
        catch (Exception)
        {
            // An exception must not reach the native code; the entry is lost.
        }
    }

    private static class JavaHandleImport
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_JavaObjectHandler_release")]
        public static extern int Release(nint thread, nint handle);
    }

    private static class Import
    {
        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_logging_listener_new")]
        public static extern int ListenerNew(nint thread, OnLogDelegate function, nint userData, out nint listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_logging_set_listener")]
        public static extern int SetListener(nint thread, nint listener);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_logging_set_log_level")]
        public static extern int SetLogLevel(nint thread, int level);

        [DllImport(
            ImportInfo.DllName,
            CallingConvention = CallingConvention.Cdecl,
            ExactSpelling = true,
            EntryPoint = "dxfg_v4_logging_set_err_level")]
        public static extern int SetErrLevel(nint thread, int level);
    }
}
