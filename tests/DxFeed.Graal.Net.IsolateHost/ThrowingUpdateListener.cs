// <copyright file="ThrowingUpdateListener.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Ipf.Live;

namespace DxFeed.Graal.Net.IsolateHost;

/// <summary>
/// An update listener of an <see cref="InstrumentProfileCollector"/> throws on its first notification. An exception
/// that leaves the native callback ends the process, so the scenario runs in this child process. It prints
/// <c>notifiedAfterException=True</c> and exits with 0 when a later update still notifies the listener.
/// </summary>
internal static class ThrowingUpdateListener
{
    /// <summary>
    /// The first argument of the command line that selects this scenario.
    /// </summary>
    public const string Option = "--ipf-throwing-listener";

    /// <summary>
    /// The message of the exception thrown by the listener; the library must not print it.
    /// </summary>
    public const string Message = "message-of-the-listener-exception";

    private const int NotNotified = 5;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Runs the scenario.
    /// </summary>
    /// <returns>The exit code: 0 when the listener is notified after its exception, 5 when it is not.</returns>
    public static int Run()
    {
        var collector = new InstrumentProfileCollector();
        var calls = 0;
        using var first = new ManualResetEventSlim();
        using var second = new ManualResetEventSlim();
        collector.AddUpdateListener(_ =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                first.Set();
                throw new InvalidOperationException(Message);
            }

            second.Set();
        });

        collector.UpdateInstrumentProfile(new InstrumentProfile { Symbol = "FIRST", Type = "STOCK" });
        if (!first.Wait(Timeout))
        {
            Console.WriteLine("notifiedFirst=False");
            return NotNotified;
        }

        collector.UpdateInstrumentProfile(new InstrumentProfile { Symbol = "SECOND", Type = "STOCK" });
        var notified = second.Wait(Timeout);
        Console.WriteLine($"notifiedAfterException={notified}");
        return notified ? 0 : NotNotified;
    }
}
