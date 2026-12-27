// <copyright file="JavaException.cs" company="Devexperts LLC">
// Copyright © 2022 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Runtime.Serialization;

namespace DxFeed.Graal.Net.Native.ErrorHandling;

/// <summary>
/// An exception class representing errors that occur within Java code during interop scenarios.
/// </summary>
/// <remarks>
/// This class encapsulates detailed information about Java exceptions,
/// including the class name, message, and stack trace from the originating Java exception.
/// Credentials in the message, the class name and the Java stack trace, such as the user info of a URL,
/// the values of the <c>user</c>, <c>password</c>, <c>login</c> and <c>token</c> properties
/// or the value of an HTTP header with a token, are replaced by <c>****</c>.
/// </remarks>
[Serializable]
public sealed class JavaException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JavaException"/> class.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="className">The class name of the Java exception.</param>
    /// <param name="stackTrace">The stack trace of the Java exception.</param>
    public JavaException(string? message, string? className, string? stackTrace)
        : base(CreateErrorMessage(Credentials.Hide(message), Credentials.Hide(className)))
    {
        JavaClassName = Credentials.Hide(className);
        JavaStackTrace = HideStackTrace(message, stackTrace);
    }

#if NET8_0_OR_GREATER
    [Obsolete("NET8_0_OR_GREATER", DiagnosticId = "SYSLIB0051")]
#endif
    private JavaException(SerializationInfo info, StreamingContext context)
        : base(info, context)
    {
        JavaClassName = info.GetString(nameof(JavaClassName));
        JavaStackTrace = info.GetString(nameof(JavaStackTrace));
    }

    /// <summary>
    /// Gets the class name of the Java exception.
    /// </summary>
    public string? JavaClassName { get; }

    /// <summary>
    /// Gets the stack trace of the Java exception.
    /// </summary>
    public string? JavaStackTrace { get; }

    /// <inheritdoc/>
    public override string StackTrace =>
        JavaStackTrace + base.StackTrace;

    /// <inheritdoc/>
#if NET8_0_OR_GREATER
    [Obsolete("NET8_0_OR_GREATER", DiagnosticId = "SYSLIB0051")]
#endif
    public override void GetObjectData(SerializationInfo info, StreamingContext context)
    {
        base.GetObjectData(info, context);
        info.AddValue(nameof(JavaClassName), JavaClassName);
        info.AddValue(nameof(JavaStackTrace), JavaStackTrace);
    }

    /// <summary>
    /// Hides the credentials in a stack trace, which the native library gives without its first line.
    /// </summary>
    /// <remarks>
    /// A message with a line break is cut in the middle: the trace starts with the rest of the message, where a
    /// credential of several lines has lost the text that tells it is one. The first line of the message is put back
    /// for the masking.
    /// </remarks>
    private static string? HideStackTrace(string? message, string? stackTrace)
    {
        var lineEnd = message?.IndexOf('\n') ?? -1;
        if (lineEnd < 0 || stackTrace == null)
        {
            return Credentials.Hide(stackTrace);
        }

        // The masked value has no line breaks, so the first line may now end where the first stack frame starts.
        var masked = Credentials.Hide(message!.Substring(0, lineEnd + 1) + stackTrace)!;
        return masked.Substring(masked.IndexOf('\n') + 1);
    }

    private static string CreateErrorMessage(string? message, string? className) =>
        $"Java exception of type '{className}' was thrown. {message}";
}
