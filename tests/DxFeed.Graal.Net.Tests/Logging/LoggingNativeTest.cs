// <copyright file="LoggingNativeTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Native.Logging;

namespace DxFeed.Graal.Net.Tests.Logging;

/// <summary>
/// The entries made of the messages of the native library: the texts are masked, and of the exception only the class
/// name and the frames are kept.
/// </summary>
[TestFixture]
public class LoggingNativeTest
{
    private const string Secret = "secret-of-the-test";

    [Test]
    public void CredentialsInTheTextsAreMasked()
    {
        var entry = LoggingNative.ToEntry(
            (int)LoggingLevel.Warn,
            1_700_000_000_123,
            $"IPC:http://reader:{Secret}@127.0.0.1:8080/all.ipf",
            42,
            $"com.example.Logger[token={Secret}]",
            $"Connecting to 127.0.0.1:7300[login=entitle:{Secret}] and https://user:{Secret}@host/path",
            null,
            null,
            false);

        Assert.Multiple(() =>
        {
            Assert.That(entry.ToString(), Does.Not.Contain(Secret));
            Assert.That(entry.Message, Does.StartWith("Connecting to 127.0.0.1:7300[login=****]"));
            Assert.That(entry.Message, Does.EndWith("https://****@host/path"));
            Assert.That(entry.ThreadName, Is.EqualTo("IPC:http://****@127.0.0.1:8080/all.ipf"));
            Assert.That(entry.Level, Is.EqualTo(LoggingLevel.Warn));
            Assert.That(entry.Time, Is.EqualTo(DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_123)));
            Assert.That(entry.ThreadId, Is.EqualTo(42));
            Assert.That(entry.ExceptionClassName, Is.Null);
            Assert.That(entry.ExceptionStackTrace, Is.Null);
        });
    }

    [Test]
    public void ExceptionKeepsItsClassNameAndFramesOnly()
    {
        // print_stack_trace of dxfg_exception_t: printStackTrace() without its first line.
        var stackTrace = string.Join(
            "\n",
            $"second line of the message {Secret}",
            "\tat com.example.Ipf.download(Ipf.java:10)",
            $"Caused by: java.io.IOException: Server returned HTTP response code: 401 for URL: http://u:{Secret}@h/",
            "\tat com.example.Http.read(Http.java:20)",
            "\t... 3 more");

        var entry = LoggingNative.ToEntry(
            (int)LoggingLevel.Error,
            0,
            "main",
            1,
            "com.example.Ipf",
            "Exception while reading instrument profiles",
            "java.io.IOException",
            stackTrace,
            true);

        Assert.Multiple(() =>
        {
            Assert.That(entry.ToString(), Does.Not.Contain(Secret));
            Assert.That(entry.ExceptionClassName, Is.EqualTo("java.io.IOException"));
            Assert.That(entry.ExceptionStackTrace, Does.Contain("\tat com.example.Ipf.download(Ipf.java:10)"));
            Assert.That(entry.ExceptionStackTrace, Does.Contain("Caused by: java.io.IOException" + Environment.NewLine));
            Assert.That(entry.ExceptionStackTrace, Does.Contain("\t... 3 more"));
            Assert.That(entry.ExceptionStackTrace, Does.Not.Contain("second line"));
        });
    }

    [Test]
    public void AbsentTextsAreEmpty()
    {
        var entry = LoggingNative.ToEntry((int)LoggingLevel.Info, 0, null, 0, null, null, null, null, true);

        Assert.Multiple(() =>
        {
            Assert.That(entry.ThreadName, Is.Empty);
            Assert.That(entry.LoggerName, Is.Empty);
            Assert.That(entry.Message, Is.Empty);
            Assert.That(entry.ExceptionClassName, Is.Empty);
            Assert.That(entry.ExceptionStackTrace, Is.Empty);
        });
    }

    [TestCase(LoggingLevel.Trace)]
    [TestCase(LoggingLevel.Debug)]
    [TestCase(LoggingLevel.Info)]
    [TestCase(LoggingLevel.Warn)]
    [TestCase(LoggingLevel.Error)]
    public void LevelOfAMessageIsKept(LoggingLevel level) =>
        Assert.That(LoggingNative.ToEntry((int)level, 0, null, 0, null, null, null, null, false).Level, Is.EqualTo(level));

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(6)]
    [TestCase(100)]
    public void UnknownLevelOfAMessageIsError(int level) =>
        Assert.That(
            LoggingNative.ToEntry(level, 0, null, 0, null, null, null, null, false).Level,
            Is.EqualTo(LoggingLevel.Error));

    [Test]
    public void SetLevelRejectsAnUnknownLevel() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Net.Logging.SetLevel((LoggingLevel)7));

    [Test]
    public void SetErrLevelRejectsAnUnknownLevel() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Net.Logging.SetErrLevel((LoggingLevel)(-1)));

    [Test]
    public void SetListenerRejectsNull() =>
        Assert.Throws<ArgumentNullException>(() => Net.Logging.SetListener(null!));
}
