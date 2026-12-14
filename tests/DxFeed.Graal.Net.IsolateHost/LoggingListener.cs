// <copyright file="LoggingListener.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Concurrent;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// Sets the listener of <see cref="Logging.SetListener"/>, which is set once per process, so the scenario runs in
/// this child process. The listener throws on its first entry. Then the scenario sets a second listener, connects to
/// a closed local port with credentials in the address (the native library logs the failed connection, and the library
/// logs the exception of a state change listener of the endpoint) and publishes
/// an event to a listener of a subscription that throws (the library logs the exception); with the level
/// <see cref="LoggingLevel.Off"/> a second such event gives no entry. It prints
/// <c>key=value</c> lines and every entry; the exit code is 0 when the scenario ran to the end.
/// </summary>
internal static class LoggingListener
{
    /// <summary>
    /// The first argument of the command line that selects this scenario.
    /// </summary>
    public const string Option = "--logging-listener";

    /// <summary>
    /// The password in the address and the message of the exception of the subscription listener; no entry may
    /// carry it.
    /// </summary>
    public const string Secret = "secret-marker-of-the-log";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Runs the scenario.
    /// </summary>
    /// <returns>The exit code: 0 when the scenario ran to the end.</returns>
    public static int Run()
    {
        var entries = new ConcurrentQueue<LogEntry>();
        var calls = 0;
        Logging.SetListener(entry =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                throw new InvalidOperationException(Secret);
            }

            entries.Enqueue(entry);
        });
        Logging.SetLevel(LoggingLevel.Debug);
        Logging.SetErrLevel(LoggingLevel.Off);

        try
        {
            Logging.SetListener(_ => { });
            Console.WriteLine("secondSet=accepted");
        }
        catch (Exception e)
        {
            Console.WriteLine($"secondSet={e.GetType().FullName}");
        }

        using (var endpoint = DXEndpoint.Create(DXEndpoint.Role.Feed))
        {
            endpoint.AddStateChangeListener((_, _) => throw new InvalidOperationException(Secret));
            endpoint.Connect($"127.0.0.1:1[user=reader,password={Secret}]");
            Wait(() => entries.Any(IsNative) && entries.Any(IsStateListener));
        }

        using (var hub = DXEndpoint.Create(DXEndpoint.Role.LocalHub))
        {
            using var subscription = hub.GetFeed().CreateSubscription(typeof(Quote));
            var thrown = 0;
            subscription.AddEventListener(_ =>
            {
                Interlocked.Increment(ref thrown);
                throw new InvalidOperationException(Secret);
            });
            subscription.AddSymbols("AAPL");
            hub.GetPublisher().PublishEvents(new Quote("AAPL") { BidPrice = 1 });
            Wait(() => entries.Any(IsSubscriptionListener));

            Logging.SetLevel(LoggingLevel.Off);
            var libraryBefore = entries.Count(e => !IsNative(e));
            hub.GetPublisher().PublishEvents(new Quote("AAPL") { BidPrice = 2 });
            Wait(() => Volatile.Read(ref thrown) >= 2);
            Thread.Sleep(500); // The entry, if any, is written after the listener throws.
            Console.WriteLine($"thrownAfterOff={Volatile.Read(ref thrown) >= 2}");
            Console.WriteLine($"libraryEntriesAfterOff={entries.Count(e => !IsNative(e)) - libraryBefore}");
        }

        foreach (var entry in entries)
        {
            Console.WriteLine($"entry: {entry}");
        }

        var library = entries.FirstOrDefault(IsSubscriptionListener);
        Console.WriteLine($"stateListenerException={entries.FirstOrDefault(IsStateListener)?.ExceptionClassName}");
        Console.WriteLine($"nativeEntries={entries.Count(IsNative)}");
        Console.WriteLine($"libraryException={library?.ExceptionClassName}");
        Console.WriteLine($"libraryLevel={library?.Level}");
        Console.WriteLine($"secretSeen={entries.Any(e => e.ToString().Contains(Secret))}");
        return 0;
    }

    private static bool IsNative(LogEntry entry) =>
        entry.LoggerName != Logging.LibraryLoggerName;

    private static bool IsStateListener(LogEntry entry) =>
        !IsNative(entry) && entry.Message.Contains("StateChangeListener");

    private static bool IsSubscriptionListener(LogEntry entry) =>
        !IsNative(entry) && !IsStateListener(entry);

    private static void Wait(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(50);
        }
    }
}
