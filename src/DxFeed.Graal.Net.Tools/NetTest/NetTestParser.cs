// <copyright file="NetTestParser.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Globalization;

namespace DxFeed.Graal.Net.Tools.NetTest;

// File May Only Contain A Single Type. The result types are small and belong to the parser.
#pragma warning disable SA1402

/// <summary>
/// The outcome of parsing a command line.
/// </summary>
public abstract record NetTestParseResult;

/// <summary>
/// The command line is valid: the tool runs with the settings.
/// </summary>
/// <param name="Settings">The settings.</param>
public sealed record NetTestRunRequest(NetTestSettings Settings) : NetTestParseResult;

/// <summary>
/// The command line asks for the usage text.
/// </summary>
public sealed record NetTestHelpRequest : NetTestParseResult;

/// <summary>
/// The command line is invalid: exit code 2 and the first line of stderr.
/// </summary>
/// <param name="Message">The text after the tool name on the first line of stderr.</param>
public sealed record NetTestUsageError(string Message) : NetTestParseResult
{
    /// <summary>
    /// Gets the exit code of a usage error.
    /// </summary>
    public static int ExitCode => 2;

    /// <summary>
    /// Gets the first line of stderr: <c>NetTest: &lt;text&gt;</c>.
    /// </summary>
    public string FirstLine =>
        NetTestParser.ToolName + ": " + Message;
}

/// <summary>
/// The command line of the NetTest tool (specification <c>nettest/1</c>): a pure function from the tokens to the
/// settings, a request for help or a usage error. It creates no isolate and prints nothing.
/// </summary>
/// <remarks>
/// The parser follows the order of the specification's reference tools: the first error wins. The arguments are
/// taken left to right (<c>-D</c> and <c>-X</c> by their prefix, then the address, then the option by its exact name,
/// the check of the mode, the value, the option itself); the rules between the options come after the last argument.
/// </remarks>
public sealed class NetTestParser
{
    /// <summary>
    /// The name of the tool in the first line of stderr.
    /// </summary>
    public const string ToolName = "NetTest";

    private const long MaxSymbols = 100_000_000;
    private const long MaxBatch = 1 << 22;
    private const long MaxInstances = 1000;
    private const double MaxRate = 1e12;

    private static readonly OptionSpec[] Options =
    {
        new("-S", Flag.Symbols, true, null),
        new("-C", Flag.Instances, true, null),
        new("-r", Flag.Rate, true, NetTestMode.Producer),
        new("--rate-limit", Flag.Rate, true, NetTestMode.Producer),
        new("-s", Flag.Stat, true, null),
        new("--stat", Flag.Stat, true, null),
        new("-n", Flag.Name, true, null),
        new("--name", Flag.Name, true, null),
        new("-c", Flag.Collector, true, null),
        new("--collector", Flag.Collector, true, null),
        new("--event", Flag.Event, true, null),
        new("--batch", Flag.Batch, true, NetTestMode.Producer),
        new("--reuse", Flag.Reuse, false, NetTestMode.Producer),
        new("--role", Flag.Role, true, null),
        new("--duration", Flag.Duration, true, null),
        new("--legacy", Flag.Legacy, false, NetTestMode.Producer),
        new("--delivery", Flag.Delivery, true, NetTestMode.Consumer),
        new("--warmup", Flag.Warmup, true, null),
        new("--summary", Flag.Summary, true, null),
        new("--metrics-port", Flag.MetricsPort, true, null),
        new("--help", Flag.Help, false, null),
        new("-h", Flag.Help, false, null),
        new("-help", Flag.Help, false, null),
        new("-w", Flag.Wildcard, false, null),
        new("--wildcard", Flag.Wildcard, false, null),
    };

    private readonly Func<string, bool> _canWriteSummary;

    /// <summary>
    /// Initializes a new instance of the <see cref="NetTestParser"/> class.
    /// </summary>
    /// <param name="canWriteSummary">
    /// Tells whether a summary file can be created at the path; the only access to the file system of the parser.
    /// </param>
    public NetTestParser(Func<string, bool> canWriteSummary) =>
        _canWriteSummary = canWriteSummary ?? throw new ArgumentNullException(nameof(canWriteSummary));

    private enum Flag
    {
        Symbols,
        Instances,
        Rate,
        Stat,
        Name,
        Collector,
        Event,
        Batch,
        Reuse,
        Role,
        Duration,
        Warmup,
        Summary,
        MetricsPort,
        Legacy,
        Delivery,
        Help,
        Wildcard,
    }

    /// <summary>
    /// Parses the arguments after the tool name, the mode first.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The settings, a request for help or the usage error.</returns>
    public NetTestParseResult Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return new NetTestUsageError("the mode is missing; the usage follows");
        }

        // A help flag wins before everything else, whatever the other arguments hold.
        if (AsksForHelp(args))
        {
            return new NetTestHelpRequest();
        }

        var state = new State(args[0], _canWriteSummary);
        var error = state.Run(args);
        // An error may quote the address or a property: their credentials are masked.
        return error != null
            ? new NetTestUsageError(NetTestSecrets.OfArguments(args).Mask(error))
            : new NetTestRunRequest(state.ToSettings(args));
    }

    private static bool IsHelpFlag(string argument) =>
        argument is "--help" or "-h" or "-help";

    /// <summary>
    /// Whether the arguments ask for the usage: a help flag anywhere except as the value of an option. An exact
    /// option name that takes a value skips the argument after it, so <c>-n --help</c> names the run <c>--help</c>.
    /// </summary>
    private static bool AsksForHelp(IReadOnlyList<string> args)
    {
        var i = 0;
        while (i < args.Count)
        {
            var argument = args[i];
            if (IsHelpFlag(argument))
            {
                return true;
            }

            if (Find(argument) is { HasValue: true })
            {
                i++;
            }

            i++;
        }

        return false;
    }

    private static OptionSpec? Find(string name)
    {
        foreach (var option in Options)
        {
            if (option.Name == name)
            {
                return option;
            }
        }

        return null;
    }

    private static bool IsDigits(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// A positive decimal integer of at most <paramref name="limit"/>; null otherwise.
    /// </summary>
    private static long? ParsePositive(string text, long limit)
    {
        if (!IsDigits(text) || text.Length > 18)
        {
            return null;
        }

        var value = long.Parse(text, CultureInfo.InvariantCulture);
        return value >= 1 && value <= limit ? value : null;
    }

    /// <summary>
    /// A time with the unit <c>ms</c>, <c>s</c> or <c>m</c> in milliseconds; null for a missing unit, a non-positive
    /// value, more than 15 digits or an overflow.
    /// </summary>
    private static long? ParseTime(string text)
    {
        string number;
        long multiplier;
        if (text.Length > 2 && text.EndsWith("ms", StringComparison.Ordinal))
        {
            number = text.Substring(0, text.Length - 2);
            multiplier = 1;
        }
        else if (text.Length > 1 && text.EndsWith('s'))
        {
            number = text.Substring(0, text.Length - 1);
            multiplier = 1000;
        }
        else if (text.Length > 1 && text.EndsWith('m'))
        {
            number = text.Substring(0, text.Length - 1);
            multiplier = 60_000;
        }
        else
        {
            return null;
        }

        if (!IsDigits(number) || number.Length > 15)
        {
            return null;
        }

        var value = long.Parse(number, CultureInfo.InvariantCulture);
        return value < 1 || value > long.MaxValue / multiplier ? null : value * multiplier;
    }

    /// <summary>
    /// A rate with the optional suffix <c>k</c>, <c>M</c> or <c>G</c> in events per second; null below 1 or above
    /// 1e12 and for anything but digits with at most one dot.
    /// </summary>
    private static long? ParseRate(string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        var number = text;
        var multiplier = 1.0;
        switch (text[text.Length - 1])
        {
            case 'k':
                multiplier = 1e3;
                number = text.Substring(0, text.Length - 1);
                break;
            case 'M':
                multiplier = 1e6;
                number = text.Substring(0, text.Length - 1);
                break;
            case 'G':
                multiplier = 1e9;
                number = text.Substring(0, text.Length - 1);
                break;
        }

        if (number.Length == 0 || number[0] == '.' || number[number.Length - 1] == '.')
        {
            return null;
        }

        var dots = 0;
        foreach (var c in number)
        {
            if (c == '.')
            {
                dots++;
            }
            else if (c is < '0' or > '9')
            {
                return null;
            }
        }

        if (dots > 1)
        {
            return null;
        }

        var rate = double.Parse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) * multiplier;
        return rate is >= 1.0 and <= MaxRate ? (long)Math.Round(rate, MidpointRounding.AwayFromZero) : null;
    }

    private static string NumberError(string flag, string value, long limit) =>
        $"{flag} needs a number from 1 to {limit}: '{value}'";

    private static string TimeError(string flag, string value) =>
        $"{flag} needs a positive time with ms, s or m (for example 10s): '{value}'";

    private static string RoleName(NetTestRole role) =>
        role switch
        {
            NetTestRole.Publisher => "PUBLISHER",
            NetTestRole.StreamPublisher => "STREAM_PUBLISHER",
            NetTestRole.Feed => "FEED",
            _ => "STREAM_FEED",
        };

    private static string EventName(NetTestEventKind kind) =>
        kind switch
        {
            NetTestEventKind.Trade => "Trade",
            NetTestEventKind.TimeAndSale => "TimeAndSale",
            _ => "Quote",
        };

    private sealed record OptionSpec(string Name, Flag Flag, bool HasValue, NetTestMode? ModeOnly);

    /// <summary>
    /// The state of one parsing: the values read so far.
    /// </summary>
    private sealed class State
    {
        private readonly string _modeText;
        private readonly Func<string, bool> _canWriteSummary;
        private readonly List<KeyValuePair<string, string>> _properties = new();
        private readonly List<string> _isolateArguments = new();
        private NetTestMode _mode;
        private string? _address;
        private long? _symbols;
        private string? _symbolsFile;
        private int _instances = 1;
        private long? _rateLimit;
        private long _periodMs = 10_000;
        private string _name = "NetTest";
        private int _batch = 100;
        private NetTestEventKind _event = NetTestEventKind.Trade;
        private NetTestCollector? _collector;
        private NetTestRole? _role;
        private bool _reuse;
        private NetTestDelivery _delivery = NetTestDelivery.Listener;
        private bool _legacy;
        private long? _durationMs;
        private long? _warmupMs;
        private string? _summaryFile;
        private string _metricsHost = "127.0.0.1";
        private int? _metricsPort;

        public State(string modeText, Func<string, bool> canWriteSummary)
        {
            _modeText = modeText;
            _canWriteSummary = canWriteSummary;
        }

        private bool IsProducer =>
            _mode == NetTestMode.Producer;

        public NetTestSettings ToSettings(IReadOnlyList<string> args) =>
            new()
            {
                Mode = _mode,
                Address = _address ?? string.Empty,
                Symbols = _symbols ?? 0,
                SymbolsFile = _symbolsFile,
                Instances = _instances,
                RateLimit = _rateLimit,
                PeriodMs = _periodMs,
                Name = _name,
                Batch = _batch,
                Event = _event,
                Collector = _collector,
                ExplicitRole = _role,
                Reuse = _reuse,
                Delivery = _delivery,
                Legacy = _legacy,
                DurationMs = _durationMs,
                WarmupMs = _warmupMs,
                SummaryFile = _summaryFile,
                MetricsHost = _metricsHost,
                MetricsPort = _metricsPort,
                Arguments = args,
                Properties = _properties,
                IsolateArguments = _isolateArguments,
            };

        public string? Run(IReadOnlyList<string> args)
        {
            switch (_modeText)
            {
                case "p":
                    _mode = NetTestMode.Producer;
                    break;
                case "c":
                    _mode = NetTestMode.Consumer;
                    break;
                default:
                    return $"unknown mode '{_modeText}'; the mode is p or c";
            }

            var index = 1;
            while (index < args.Count)
            {
                var argument = args[index++];
                string? error;
                if (argument.StartsWith("-D", StringComparison.Ordinal))
                {
                    error = ParseProperty(argument);
                }
                else if (argument.StartsWith("-X", StringComparison.Ordinal))
                {
                    error = ParseIsolateArgument(argument);
                }
                else if (argument.Length < 2 || argument[0] != '-')
                {
                    error = SetAddress(argument);
                }
                else
                {
                    error = ParseOption(args, ref index, argument);
                }

                if (error != null)
                {
                    return error;
                }
            }

            return Validate();
        }

        private string? SetAddress(string argument)
        {
            if (_address != null)
            {
                return $"unexpected argument '{argument}' after the address '{_address}'";
            }

            _address = argument;
            return null;
        }

        private string? ParseOption(IReadOnlyList<string> args, ref int index, string argument)
        {
            // A long option may carry its value after the first '='.
            var flag = argument;
            string? inlineValue = null;
            var equals = argument.IndexOf('=');
            if (equals >= 0 && argument.StartsWith("--", StringComparison.Ordinal))
            {
                flag = argument.Substring(0, equals);
                inlineValue = argument.Substring(equals + 1);
            }

            if (Find(flag) is not { } spec)
            {
                return $"unknown flag {flag}";
            }

            if (spec.ModeOnly is { } only && only != _mode)
            {
                return only == NetTestMode.Producer
                    ? $"{flag} is an option of the mode p"
                    : $"{flag} is an option of the mode c";
            }

            string value;
            if (spec.HasValue)
            {
                if (inlineValue != null)
                {
                    value = inlineValue;
                }
                else if (index < args.Count)
                {
                    value = args[index++];
                }
                else
                {
                    return $"missing value of {flag}";
                }
            }
            else if (inlineValue != null)
            {
                return $"{flag} takes no value: '{argument}'";
            }
            else
            {
                value = string.Empty;
            }

            return Apply(spec.Flag, flag, value);
        }

        private string? Apply(Flag flag, string name, string value)
        {
            switch (flag)
            {
                case Flag.Symbols:
                    return ParseSymbols(name, value);
                case Flag.Instances:
                    if (ParsePositive(value, MaxInstances) is not { } instances)
                    {
                        return NumberError(name, value, MaxInstances);
                    }

                    _instances = (int)instances;
                    return null;
                case Flag.Rate:
                    return ParseRateOption(name, value);
                case Flag.Stat:
                    if (ParseTime(value) is not { } period)
                    {
                        return TimeError(name, value);
                    }

                    _periodMs = period;
                    return null;
                case Flag.Name:
                    if (value.Length == 0)
                    {
                        return $"{name} needs a non-empty name";
                    }

                    _name = value;
                    return null;
                case Flag.Collector:
                    return ParseCollector(name, value);
                case Flag.Event:
                    return ParseEvent(name, value);
                case Flag.Delivery:
                    switch (value)
                    {
                        case "listener":
                            _delivery = NetTestDelivery.Listener;
                            return null;
                        case "poll":
                            _delivery = NetTestDelivery.Poll;
                            return null;
                        default:
                            return $"{name} is listener or poll: '{value}'";
                    }

                case Flag.Batch:
                    if (ParsePositive(value, MaxBatch) is not { } batch)
                    {
                        return NumberError(name, value, MaxBatch);
                    }

                    _batch = (int)batch;
                    return null;
                case Flag.Reuse:
                    _reuse = true;
                    return null;
                case Flag.Role:
                    return ParseRole(name, value);
                case Flag.Duration:
                    if (ParseTime(value) is not { } duration)
                    {
                        return TimeError(name, value);
                    }

                    _durationMs = duration;
                    return null;
                case Flag.Warmup:
                    if (ParseTime(value) is not { } warmup)
                    {
                        return TimeError(name, value);
                    }

                    _warmupMs = warmup;
                    return null;
                case Flag.Summary:
                    if (value.Length == 0 || !_canWriteSummary(value))
                    {
                        return $"{name} cannot write to the directory of '{value}'";
                    }

                    _summaryFile = value;
                    return null;
                case Flag.MetricsPort:
                    return ParseMetricsPort(name, value);
                case Flag.Legacy:
                    _legacy = true;
                    return null;
                case Flag.Wildcard:
                    return $"unsupported QD flag: {name} (the wildcard subscription)";
                default:
                    return null;
            }
        }

        private string? ParseSymbols(string flag, string value)
        {
            var at = value.IndexOf('@');
            var head = at >= 0 ? value.Substring(0, at) : value;
            if (head.Contains('{'))
            {
                return $"unsupported QD flag: the symbol length '{{len,max}}' in '{flag} {value}'";
            }

            if (head.Contains('/'))
            {
                return $"unsupported QD flag: the symbol split '/r' or '/s' in '{flag} {value}'";
            }

            if (ParsePositive(head, MaxSymbols) is not { } total)
            {
                return $"{flag} needs <total> or <total>@<file>, where <total> is a number from 1 to {MaxSymbols}: " +
                       $"'{value}'";
            }

            _symbols = total;
            _symbolsFile = null;
            if (at >= 0)
            {
                var file = value.Substring(at + 1);
                if (file.Length == 0)
                {
                    return $"{flag} has no file name after '@': '{value}'";
                }

                _symbolsFile = file;
            }

            return null;
        }

        private string? ParseRateOption(string flag, string value)
        {
            if (value.Contains(';'))
            {
                return $"unsupported QD flag: the rate limiter bucket ';<time>' in '{flag} {value}'";
            }

            if (value.Length < 3 || !value.StartsWith("*/", StringComparison.Ordinal))
            {
                return $"{flag} needs */<rate> (for example */500k): '{value}'";
            }

            if (ParseRate(value.Substring(2)) is not { } rate)
            {
                return $"{flag} has a bad rate (a positive number with an optional k, M or G): '{value}'";
            }

            _rateLimit = rate;
            return null;
        }

        /// <summary>
        /// <c>[host:]port</c>, the port from 0 to 65535; the host is the text before the last colon.
        /// </summary>
        private string? ParseMetricsPort(string flag, string value)
        {
            var colon = value.LastIndexOf(':');
            var host = colon >= 0 ? value.Substring(0, colon) : "127.0.0.1";
            var port = colon >= 0 ? value.Substring(colon + 1) : value;
            if (host.Length == 0 || !IsDigits(port) || port.Length > 5 ||
                !int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
                number > 65535)
            {
                return $"{flag} needs [<host>:]<port>, where <port> is a number from 0 to 65535: '{value}'";
            }

            _metricsHost = host;
            _metricsPort = number;
            return null;
        }

        private string? ParseCollector(string flag, string value)
        {
            switch (value)
            {
                case "stream":
                    _collector = NetTestCollector.Stream;
                    return null;
                case "ticker":
                    _collector = NetTestCollector.Ticker;
                    return null;
                case "history":
                    return $"{flag} history is reserved";
                default:
                    return $"{flag} is stream or ticker: '{value}'";
            }
        }

        private string? ParseEvent(string flag, string value)
        {
            switch (value)
            {
                case "Trade":
                    _event = NetTestEventKind.Trade;
                    return null;
                case "TimeAndSale":
                    _event = NetTestEventKind.TimeAndSale;
                    return null;
                case "Quote":
                    _event = NetTestEventKind.Quote;
                    return null;
                default:
                    return $"{flag} is Trade, TimeAndSale or Quote: '{value}'";
            }
        }

        private string? ParseRole(string flag, string value)
        {
            var (first, second) = IsProducer
                ? (NetTestRole.Publisher, NetTestRole.StreamPublisher)
                : (NetTestRole.Feed, NetTestRole.StreamFeed);
            if (value == RoleName(first))
            {
                _role = first;
            }
            else if (value == RoleName(second))
            {
                _role = second;
            }
            else
            {
                return $"{flag} is {RoleName(first)} or {RoleName(second)}: '{value}'";
            }

            return null;
        }

        /// <summary>
        /// <c>-D&lt;key&gt;=&lt;value&gt;</c>, split at the first <c>=</c>; the key is not empty.
        /// </summary>
        private string? ParseProperty(string argument)
        {
            var equals = argument.IndexOf('=');
            if (equals < 3)
            {
                return $"-D needs <key>=<value>: '{argument}'";
            }

            _properties.Add(new(argument.Substring(2, equals - 2), argument.Substring(equals + 1)));
            return null;
        }

        /// <summary>
        /// The isolate checks the <c>-XX:</c> options and the sizes of <c>-Xmx</c>, <c>-Xms</c>, <c>-Xmn</c> and
        /// <c>-Xss</c>, but ignores other <c>-X</c> arguments, so a typo there would go unnoticed: they are rejected
        /// here.
        /// </summary>
        private string? ParseIsolateArgument(string argument)
        {
            var hasValue = argument.Length > 4;
            var size = hasValue && (argument.StartsWith("-Xmx", StringComparison.Ordinal) ||
                                    argument.StartsWith("-Xms", StringComparison.Ordinal) ||
                                    argument.StartsWith("-Xmn", StringComparison.Ordinal) ||
                                    argument.StartsWith("-Xss", StringComparison.Ordinal));
            var option = hasValue && argument.StartsWith("-XX:", StringComparison.Ordinal);
            if (!size && !option)
            {
                return $"{argument} is not an option of the isolate, which takes -Xmx<size>, -Xms<size>, " +
                       "-Xmn<size>, -Xss<size> and -XX:<option>";
            }

            _isolateArguments.Add(argument);
            return null;
        }

        /// <summary>
        /// The rules between the options, after all of them are read (a repeated option takes its last value).
        /// </summary>
        private string? Validate()
        {
            if (string.IsNullOrEmpty(_address))
            {
                return "the address is missing";
            }

            if (_symbols == null)
            {
                return "-S is missing";
            }

            if (_instances > 1 && _address![0] == ':')
            {
                return $"-C {_instances} cannot be used with the server address '{_address}': " +
                       "every instance would bind the same port";
            }

            var eventName = EventName(_event);
            var lasting = _event != NetTestEventKind.TimeAndSale;
            if (_collector == NetTestCollector.Ticker && !lasting)
            {
                return $"-c ticker needs --event Trade or Quote: {eventName} has no ticker contract";
            }

            if (_collector is not { } collector || _role is not { } role)
            {
                return null;
            }

            // The ticker contract needs the roles that write and read it.
            if (collector == NetTestCollector.Ticker && role is NetTestRole.StreamPublisher or NetTestRole.StreamFeed)
            {
                return $"--role {RoleName(role)} conflicts with -c ticker for {eventName}";
            }

            // FEED receives Trade and Quote through the ticker contract, not the stream contract of -c stream.
            if (collector == NetTestCollector.Stream && role == NetTestRole.Feed && lasting)
            {
                return $"--role {RoleName(role)} conflicts with -c stream for {eventName}";
            }

            return null;
        }
    }
}
