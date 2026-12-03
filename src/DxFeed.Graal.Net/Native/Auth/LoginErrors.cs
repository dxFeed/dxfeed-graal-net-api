// <copyright file="LoginErrors.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;

namespace DxFeed.Graal.Net.Native.Auth;

/// <summary>
/// Reports the errors of the login handlers that cannot be thrown to the caller.
/// The code that makes or fetches tokens may put a token or a password into the message of an exception, so a report
/// carries a fixed phrase, the type name of the exception and its stack trace, never the message or
/// <see cref="Exception.ToString"/>.
/// </summary>
internal static class LoginErrors
{
    /// <summary>
    /// Writes a line to <see cref="Console.Error"/>: the phrase, the type name of the exception and its stack trace.
    /// It never throws.
    /// </summary>
    /// <param name="phrase">The fixed phrase that tells what failed.</param>
    /// <param name="e">The exception.</param>
    public static void Write(string phrase, Exception e)
    {
        try
        {
            // ToDo Add log entry.
            Console.Error.WriteLine($"{phrase}: {TypeName(e)}{Environment.NewLine}{e.StackTrace}");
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
}
