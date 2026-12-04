// <copyright file="LoginErrorsTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.Auth;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Auth;

/// <summary>
/// Checks that the reports of the login errors carry the stack frames of an exception and never its messages.
/// </summary>
[TestFixture]
public class LoginErrorsTest
{
    private const string Marker = "SECRET-MARKER";

    [Test]
    public void FramesOfJavaExceptionHaveNoMessageOfACause()
    {
        // The Java stack trace as the library passes it: printStackTrace() without its first line, so the rest of a
        // multi-line message, the causes and the suppressed exceptions keep their messages.
        var java = string.Join(
            "\n",
            $"second line of the message {Marker}",
            "\tat com.example.Login.answer(Login.java:10)",
            $"\tSuppressed: java.lang.IllegalStateException: {Marker}",
            "\t\tat com.example.Login.close(Login.java:20)",
            $"Caused by: java.io.IOException: {Marker}",
            "\tat com.example.Net.read(Net.java:30)",
            "\t... 5 more",
            "Caused by: java.lang.NullPointerException",
            "\tat com.example.Net.parse(Net.java:40)");
        var e = Thrown(new JavaException(Marker, "java.lang.RuntimeException", java));

        var frames = LoginErrors.Frames(e);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Does.Not.Contain(Marker), "A message reached the frames");
            Assert.That(frames, Does.Contain("\tat com.example.Login.answer(Login.java:10)"));
            Assert.That(frames, Does.Contain("\tSuppressed: java.lang.IllegalStateException"));
            Assert.That(frames, Does.Contain("\t\tat com.example.Login.close(Login.java:20)"));
            Assert.That(frames, Does.Contain("Caused by: java.io.IOException"));
            Assert.That(frames, Does.Contain("\t... 5 more"));
            Assert.That(frames, Does.Contain("Caused by: java.lang.NullPointerException"));
            Assert.That(frames, Does.Contain(nameof(Thrown)), "No .NET frames");
        });
    }

    [Test]
    public void FramesOfExceptionAreItsStackTrace()
    {
        var e = Thrown(new InvalidOperationException(Marker));

        var frames = LoginErrors.Frames(e);

        Assert.Multiple(() =>
        {
            Assert.That(frames, Is.EqualTo(e.StackTrace));
            Assert.That(frames, Does.Not.Contain(Marker));
        });
    }

    private static Exception Thrown(Exception e)
    {
        try
        {
            throw e;
        }
        catch (Exception thrown)
        {
            return thrown;
        }
    }
}
