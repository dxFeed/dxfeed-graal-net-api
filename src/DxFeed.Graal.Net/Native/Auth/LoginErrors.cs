// <copyright file="LoginErrors.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Native.Auth;

/// <summary>
/// Reports the errors of the login handlers and of the other callbacks that cannot be thrown to the caller, through
/// the log of the library (<see cref="Log"/>).
/// The code that makes or fetches tokens may put a token or a password into the message of an exception, so a report
/// carries a fixed phrase, the type name of the exception and its stack frames, never the message,
/// <see cref="Exception.ToString"/> or the Java stack trace as the library prints it, which holds the messages of the
/// causes.
/// </summary>
internal static class LoginErrors
{
    /// <summary>
    /// Logs the error with <see cref="Log.Error"/>: the phrase, the type name of the exception and its stack frames.
    /// It never throws.
    /// </summary>
    /// <param name="phrase">The fixed phrase that tells what failed.</param>
    /// <param name="e">The exception.</param>
    public static void Write(string phrase, Exception e) =>
        Log.Error(phrase, e);

    /// <summary>
    /// Gets the full type name of the exception, the only text of it that the reports carry.
    /// </summary>
    /// <param name="e">The exception.</param>
    /// <returns>The full name of the type.</returns>
    public static string TypeName(Exception e) =>
        Log.TypeName(e);

    /// <summary>
    /// Gets the stack frames of the exception without a message. For a <see cref="JavaException"/> they are its Java
    /// frames, with the class names of its causes but not their messages, and then its .NET frames.
    /// </summary>
    /// <param name="e">The exception.</param>
    /// <returns>The frames, one per line.</returns>
    public static string Frames(Exception e) =>
        Log.Frames(e);
}
