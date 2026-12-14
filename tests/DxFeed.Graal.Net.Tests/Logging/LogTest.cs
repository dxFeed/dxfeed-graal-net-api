// <copyright file="LogTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Logging;

/// <summary>
/// The log of the library itself (<see cref="Log"/>): the default output to <see cref="Console.Error"/>, the listener
/// and the level. The listener of the facade is set directly, without the native listener, which is set once per
/// process (see <see cref="LoggingListenerTest"/>).
/// </summary>
[TestFixture]
[NonParallelizable] // Swaps Console.Error and the listener of the facade.
public class LogTest
{
    private const string Secret = "secret-in-the-message";

    private TextWriter _originalError = null!;
    private StringWriter _error = null!;

    [SetUp]
    public void SetUp()
    {
        _originalError = Console.Error;
        _error = new StringWriter();
        Console.SetError(TextWriter.Synchronized(_error));
    }

    [TearDown]
    public void TearDown()
    {
        Log.Listener = null;
        Log.Level = LoggingLevel.All;
        Console.SetError(_originalError);
        _error.Dispose();
    }

    [Test]
    public void ErrorWithoutListenerGoesToStderrAsTypeAndFrames()
    {
        var e = Thrown(new InvalidOperationException(Secret));

        Log.Error("Exception in a test callback", e);

        var error = _error.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(
                error,
                Does.StartWith("Exception in a test callback: System.InvalidOperationException" + Environment.NewLine));
            Assert.That(error, Does.Contain(nameof(Thrown)), "No frames");
            Assert.That(error, Does.Not.Contain(Secret), "The message of the exception is printed");
        });
    }

    [Test]
    public void ErrorWithListenerGoesToTheListenerOnly()
    {
        var entries = new List<LogEntry>();
        Log.Listener = entries.Add;
        var e = Thrown(new InvalidOperationException(Secret));

        Log.Error("Exception in a test callback", e);

        Assert.That(entries, Has.Count.EqualTo(1));
        var entry = entries[0];
        Assert.Multiple(() =>
        {
            Assert.That(_error.ToString(), Is.Empty);
            Assert.That(entry.Level, Is.EqualTo(LoggingLevel.Error));
            Assert.That(entry.LoggerName, Is.EqualTo(Net.Logging.LibraryLoggerName));
            Assert.That(entry.Message, Is.EqualTo("Exception in a test callback"));
            Assert.That(entry.ExceptionClassName, Is.EqualTo(typeof(InvalidOperationException).FullName));
            Assert.That(entry.ExceptionStackTrace, Does.Contain(nameof(Thrown)));
            Assert.That(entry.ThreadId, Is.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(entry.Time, Is.EqualTo(DateTimeOffset.UtcNow).Within(TimeSpan.FromMinutes(1)));
            Assert.That(entry.ToString(), Does.Not.Contain(Secret));
            Assert.That(entry.ToString(), Does.Contain("Error"));
        });
    }

    [Test]
    public void MessageBelowTheLevelIsDropped()
    {
        var entries = new List<LogEntry>();
        Log.Level = LoggingLevel.Error;

        Log.Warn("A warning to the console");
        Log.Listener = entries.Add;
        Log.Warn("A warning to the listener");
        Log.Level = LoggingLevel.Off;
        Log.Error("An error", Thrown(new InvalidOperationException(Secret)));

        Assert.Multiple(() =>
        {
            Assert.That(_error.ToString(), Is.Empty);
            Assert.That(entries, Is.Empty);
        });
    }

    [Test]
    public void ExceptionOfTheListenerGoesToStderrAndTheLogGoesOn()
    {
        var calls = 0;
        Log.Listener = _ =>
        {
            if (++calls == 1)
            {
                throw new InvalidOperationException(Secret);
            }
        };

        Log.Warn("First");
        Log.Warn("Second");

        var error = _error.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(error, Does.StartWith("Exception in the logging listener: System.InvalidOperationException"));
            Assert.That(error, Does.Not.Contain(Secret));
        });
    }

    [Test]
    public void MessageLoggedByTheListenerIsDropped()
    {
        var messages = new List<string>();
        Log.Listener = entry =>
        {
            messages.Add(entry.Message);
            Log.Warn("Logged by the listener");
        };

        Log.Warn("First");
        Log.Warn("Second");

        Assert.Multiple(() =>
        {
            Assert.That(messages, Is.EqualTo(new[] { "First", "Second" }));
            Assert.That(_error.ToString(), Is.Empty);
        });
    }

    [Test]
    public void TheListenerIsCalledOneEntryAtATime()
    {
        var inside = 0;
        var overlapped = false;
        var count = 0;
        Log.Listener = _ =>
        {
            if (Interlocked.Increment(ref inside) > 1)
            {
                overlapped = true;
            }

            Thread.SpinWait(1000);
            Interlocked.Decrement(ref inside);
            Interlocked.Increment(ref count);
        };

        Parallel.For(0, 200, i => Log.Warn("Parallel"));

        Assert.Multiple(() =>
        {
            Assert.That(overlapped, Is.False);
            Assert.That(count, Is.EqualTo(200));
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
