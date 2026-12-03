// <copyright file="NetTestHelp.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.Collections.Generic;

namespace DxFeed.Graal.Net.Tools.NetTest;

/// <summary>
/// The usage text of the NetTest tool.
/// </summary>
public static class NetTestHelp
{
    /// <summary>
    /// The version of the specification that the tool follows; the usage ends with it.
    /// </summary>
    public const string SpecVersion = "nettest/1";

    /// <summary>
    /// The synopsis of the tool.
    /// </summary>
    public const string Synopsis = "NetTest p|c <address> -S <symbols> [options]";

    /// <summary>
    /// Gets the lines of the usage text after the synopsis, without the closing line with the specification version.
    /// </summary>
    public static IReadOnlyList<string> OptionLines { get; } = new[]
    {
        "  p                    publish generated events",
        "  c                    receive them and report the end-to-end lag",
        "  <address>            host:port to connect to, :port to listen on",
        "  -S <total>           the symbols: the <total> generated symbols of QD NetTest",
        "  -S <total>@<file>    the first <total> symbols of the IPF file, in file order",
        "  -C <n>               the number of instances, default 1 (not above 1 with a :port address);",
        "                       on c the instances share the symbols",
        "  -r, --rate-limit */<rate>",
        "                       p: the total rate in events per second, with k, M or G (*/1M)",
        "  -s, --stat <period>  the statistics period, default 10s (ms, s or m)",
        "  -n, --name <name>    the name in the statistics lines, default NetTest",
        "  -c, --collector <contract>",
        "                       stream or ticker: the contract that the consumer receives and the",
        "                       default roles (none: PUBLISHER and STREAM_FEED)",
        "  --event <type>       Trade (default), TimeAndSale or Quote",
        "  --role <role>        PUBLISHER or STREAM_PUBLISHER on p, FEED or STREAM_FEED on c",
        "  --batch <n>          p: the events per publishing call, default 100",
        "  --reuse              p: republish the pre-built events in place instead of copying them",
        "  --legacy             p: publish through the deprecated entry point of the API",
        "  --delivery <how>     c: listener (default) or poll: take the events from a listener or poll",
        "                       them from an event queue of the subscription",
        "  --duration <time>    end the run after the time (ms, s or m); Ctrl+C ends it at once",
        "  --warmup <time>      leave the first <time> out of the e2e lag of the summary; on c it starts",
        "                       at the first record, on p at the first batch",
        "  --summary <file>     write the JSON summary of the run (nettest-summary/1) at the end",
        "  --metrics-port [<host>:]<port>",
        "                       serve /metrics in the Prometheus text format; the host defaults to",
        "                       127.0.0.1, port 0 takes a free port",
        "  -D<key>=<value>      set a system property before the first endpoint is created",
        "                       (dxscheme.nanoTime also goes to the builder of every endpoint, default true)",
        "  -Xmx<size>, -Xms<size>, -Xmn<size>, -Xss<size>",
        "                       the maximum, initial and young generation heap sizes and the thread stack size of the",
        "                       isolate (512m, 1g)",
        "  -XX:<option>         an option of the isolate (for example -XX:+PrintGC -XX:+PrintGCSummary)",
        "  --help, -h, -help    print this text and exit",
        string.Empty,
        "A long option also takes its value as --option=value.",
        string.Empty,
    };

    /// <summary>
    /// Gets the usage text without the final line break.
    /// </summary>
    /// <param name="lineBreak">The line break.</param>
    /// <returns>The usage text, closed by the line <c>spec_version nettest/1</c>.</returns>
    public static string GetText(string lineBreak) =>
        "Usage: " + Synopsis + lineBreak + lineBreak +
        string.Join(lineBreak, OptionLines) + lineBreak +
        "spec_version " + SpecVersion;
}
