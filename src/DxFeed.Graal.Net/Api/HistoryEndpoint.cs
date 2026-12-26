// <copyright file="HistoryEndpoint.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Native.CandleWebService;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Api;

/// <summary>
/// Downloads the history of time series events, such as candles or time and sales, from the dxFeed candle web service
/// (<c>candledata</c>) without a feed connection. Create it with <see cref="NewBuilder"/>:
/// <code>
/// using var endpoint = HistoryEndpoint.NewBuilder()
///     .WithAddress("https://tools.dxfeed.com/candledata")
///     .WithUserName(user)
///     .WithPassword(password)
///     .Build();
/// var candles = endpoint.GetTimeSeries&lt;Candle&gt;(CandleSymbol.ValueOf("AAPL{=d}"), from, to);
/// </code>
///
/// <p>Each request sends the event type, the symbol, the time range, the format and the compression to the service,
/// then reads and parses the whole response. It fails when the connection is not established in 30 seconds or when the
/// service sends nothing for 60 seconds, unless the builder sets other timeouts
/// (<see cref="Builder.WithConnectTimeout"/>, <see cref="Builder.WithReadTimeout"/>). Nothing limits the time of the
/// whole request: use <see cref="GetTimeSeriesAsync{TE}(object, long, long, CancellationToken)"/> with a token to
/// abort it.</p>
///
/// <p>Known limitations of the native SDK that this class wraps:
/// <list type="bullet">
/// <item>The time range is sent as the local time of the process without the time zone, and the service reads it
/// in its own time zone, so the events returned are shifted by the difference between the two zones.
/// Widen the range or filter the events by their time when the zones differ.</item>
/// <item>Before the Graal Native SDK 3.21.0 the symbol is sent as is, without URL encoding, so a symbol with
/// <c>&amp;</c>, <c>#</c> or spaces is not passed correctly.</item>
/// </list>
/// </p>
///
/// <p>The endpoint may be used from several threads at once; the requests run in parallel. The asynchronous requests of
/// all the endpoints of the process share a pool of at most 16 threads, and further ones wait for a free thread.
/// The credentials are never shown: <see cref="ToString"/> hides the user info of the address, and the texts of the
/// exceptions hide the credentials that the service or the network layer mention.</p>
/// </summary>
public sealed class HistoryEndpoint : IDisposable
{
    private readonly HistoryEndpointBuilderHandle builder;
    private readonly string address;
    private volatile bool disposed;

    private HistoryEndpoint(
        HistoryEndpointBuilderHandle builder,
        string address,
        HistoryEndpointCompression compression,
        HistoryEndpointFormat format)
    {
        this.builder = builder;
        this.address = address;
        Compression = compression;
        Format = format;
    }

    /// <summary>
    /// Gets the compression of the data that the service sends.
    /// </summary>
    public HistoryEndpointCompression Compression { get; }

    /// <summary>
    /// Gets the format of the data that the service sends.
    /// </summary>
    public HistoryEndpointFormat Format { get; }

    /// <summary>
    /// Creates a builder with the <see cref="HistoryEndpointCompression.Zip"/> compression and the
    /// <see cref="HistoryEndpointFormat.Binary"/> format; the address and the credentials are not set.
    /// </summary>
    /// <returns>The new builder.</returns>
    public static Builder NewBuilder() =>
        new();

    /// <summary>
    /// Requests the events of the type <typeparamref name="TE"/> and the symbol within a time range from the service
    /// and blocks the calling thread until the response is read and parsed.
    /// </summary>
    /// <param name="symbol">
    /// The symbol, such as <c>"AAPL"</c> for time and sales or a <see cref="Events.Candles.CandleSymbol"/> for
    /// candles; its string form is sent to the service.
    /// </param>
    /// <param name="fromTime">The start of the range, inclusive, in milliseconds since the Unix epoch.</param>
    /// <param name="toTime">The end of the range, inclusive, in milliseconds since the Unix epoch.</param>
    /// <typeparam name="TE">The time series event type, such as <see cref="Events.Candles.Candle"/>.</typeparam>
    /// <returns>A new list of the events in the order the service sent them; it may be empty.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="toTime"/> is before <paramref name="fromTime"/>, or <typeparamref name="TE"/> has no
    /// <see cref="EventCodeAttribute"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">If the endpoint is disposed.</exception>
    /// <exception cref="JavaException">If the request, the reading or the parsing of the response fails.</exception>
    public IList<TE> GetTimeSeries<TE>(object symbol, long fromTime, long toTime)
        where TE : ITimeSeriesEvent
    {
        CheckRequest(symbol, fromTime, toTime);
        using var endpoint = NewNativeEndpoint();
        return endpoint.GetTimeSeries<TE>(symbol, fromTime, toTime);
    }

    /// <summary>
    /// Requests the events of the type <typeparamref name="TE"/> and the symbol within a time range from the service
    /// and blocks the calling thread until the response is read and parsed.
    /// </summary>
    /// <param name="symbol">
    /// The symbol, such as <c>"AAPL"</c> for time and sales or a <see cref="Events.Candles.CandleSymbol"/> for
    /// candles; its string form is sent to the service.
    /// </param>
    /// <param name="from">The start of the range, inclusive.</param>
    /// <param name="to">The end of the range, inclusive.</param>
    /// <typeparam name="TE">The time series event type, such as <see cref="Events.Candles.Candle"/>.</typeparam>
    /// <returns>A new list of the events in the order the service sent them; it may be empty.</returns>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="to"/> is before <paramref name="from"/>, or <typeparamref name="TE"/> has no
    /// <see cref="EventCodeAttribute"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">If the endpoint is disposed.</exception>
    /// <exception cref="JavaException">If the request, the reading or the parsing of the response fails.</exception>
    public IList<TE> GetTimeSeries<TE>(object symbol, DateTimeOffset from, DateTimeOffset to)
        where TE : ITimeSeriesEvent =>
        GetTimeSeries<TE>(symbol, from.ToUnixTimeMilliseconds(), to.ToUnixTimeMilliseconds());

    /// <summary>
    /// Requests the events of the type <typeparamref name="TE"/> and the symbol within a time range from the service
    /// without blocking the calling thread.
    ///
    /// <p>The request runs on a pool of the native SDK with at most 16 threads for the whole process; further requests
    /// wait for a free thread.</p>
    ///
    /// <p>A cancellation of the <paramref name="token"/> ends the task as cancelled at once, aborts the request and
    /// closes its connection, also while the service does not answer or stops in the middle of the response. A request
    /// that resolves the host name or connects at that moment, or sets up a tunnel through a proxy, keeps its thread
    /// until this step ends or its timeout expires; so do not turn the timeouts off without a need.</p>
    /// </summary>
    /// <param name="symbol">
    /// The symbol, such as <c>"AAPL"</c> for time and sales or a <see cref="Events.Candles.CandleSymbol"/> for
    /// candles; its string form is sent to the service.
    /// </param>
    /// <param name="fromTime">The start of the range, inclusive, in milliseconds since the Unix epoch.</param>
    /// <param name="toTime">The end of the range, inclusive, in milliseconds since the Unix epoch.</param>
    /// <param name="token">The cancellation token.</param>
    /// <typeparam name="TE">The time series event type, such as <see cref="Events.Candles.Candle"/>.</typeparam>
    /// <returns>
    /// The task for a new list of the events in the order the service sent them; the list may be empty.
    /// The task is cancelled when the <paramref name="token"/> is cancelled (also when it is already cancelled; then
    /// no request is made), and fails with <see cref="JavaException"/> when the request, the reading or the parsing
    /// of the response fails.
    /// </returns>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="toTime"/> is before <paramref name="fromTime"/>, or <typeparamref name="TE"/> has no
    /// <see cref="EventCodeAttribute"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">If the endpoint is disposed.</exception>
    /// <exception cref="JavaException">If the request cannot be made.</exception>
    /// <exception cref="NotSupportedException">If the Graal Native SDK library is older than 3.21.0.</exception>
    public Task<IList<TE>> GetTimeSeriesAsync<TE>(
        object symbol,
        long fromTime,
        long toTime,
        CancellationToken token = default)
        where TE : ITimeSeriesEvent
    {
        CheckRequest(symbol, fromTime, toTime);
        _ = EventCodeAttribute.GetEventCode(typeof(TE));
        if (token.IsCancellationRequested)
        {
            return Task.FromCanceled<IList<TE>>(token);
        }

        HistoryEndpointBuilderHandle.RequireRequestControl();

        // The SDK keeps the settings for the request, so neither this Dispose nor the one of this endpoint stops it.
        using var endpoint = NewNativeEndpoint();
        return AsIListAsync(endpoint.GetTimeSeriesAsync<TE>(symbol, fromTime, toTime, token));
    }

    /// <summary>
    /// Requests the events of the type <typeparamref name="TE"/> and the symbol within a time range from the service
    /// without blocking the calling thread.
    /// See <see cref="GetTimeSeriesAsync{TE}(object, long, long, CancellationToken)"/>.
    /// </summary>
    /// <param name="symbol">
    /// The symbol, such as <c>"AAPL"</c> for time and sales or a <see cref="Events.Candles.CandleSymbol"/> for
    /// candles; its string form is sent to the service.
    /// </param>
    /// <param name="from">The start of the range, inclusive.</param>
    /// <param name="to">The end of the range, inclusive.</param>
    /// <param name="token">The cancellation token.</param>
    /// <typeparam name="TE">The time series event type, such as <see cref="Events.Candles.Candle"/>.</typeparam>
    /// <returns>
    /// The task for a new list of the events in the order the service sent them; the list may be empty.
    /// The task is cancelled when the <paramref name="token"/> is cancelled (also when it is already cancelled; then
    /// no request is made), and fails with <see cref="JavaException"/> when the request, the reading or the parsing
    /// of the response fails.
    /// </returns>
    /// <exception cref="ArgumentNullException">If <paramref name="symbol"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// If <paramref name="to"/> is before <paramref name="from"/>, or <typeparamref name="TE"/> has no
    /// <see cref="EventCodeAttribute"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">If the endpoint is disposed.</exception>
    /// <exception cref="JavaException">If the request cannot be made.</exception>
    /// <exception cref="NotSupportedException">If the Graal Native SDK library is older than 3.21.0.</exception>
    public Task<IList<TE>> GetTimeSeriesAsync<TE>(
        object symbol,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken token = default)
        where TE : ITimeSeriesEvent =>
        GetTimeSeriesAsync<TE>(symbol, from.ToUnixTimeMilliseconds(), to.ToUnixTimeMilliseconds(), token);

    /// <summary>
    /// Releases the endpoint; later requests throw <see cref="ObjectDisposedException"/>.
    /// The requests in progress are not stopped: they run to their end.
    /// </summary>
    public void Dispose()
    {
        disposed = true;
        builder.Dispose();
    }

    /// <summary>
    /// Returns the address of the service, without its user info, the compression and the format.
    /// </summary>
    /// <returns>The string representation of the endpoint.</returns>
    public override string ToString() =>
        $"HistoryEndpoint{{Address={address}, Compression={Compression}, Format={Format}}}";

    private static async Task<IList<TE>> AsIListAsync<TE>(Task<List<TE>> events) =>
        await events.ConfigureAwait(false);

    private void CheckRequest(object symbol, long fromTime, long toTime)
    {
        if (symbol == null)
        {
            throw new ArgumentNullException(nameof(symbol));
        }

        if (toTime < fromTime)
        {
            throw new ArgumentException(
                $"The time range ends ({toTime}) before it starts ({fromTime}).",
                nameof(toTime));
        }

#if NET7_0_OR_GREATER
        ObjectDisposedException.ThrowIf(disposed, this);
#else
        if (disposed)
        {
            throw new ObjectDisposedException(GetType().FullName);
        }
#endif
    }

    // A native endpoint per request: before SDK 3.21.0 the SDK endpoint formats the time range with a date format
    // that is not safe for concurrent use, so the requests of this endpoint do not share one.
    private HistoryEndpointHandle NewNativeEndpoint() =>
        builder.Build();

    /// <summary>
    /// Collects the settings of a <see cref="HistoryEndpoint"/>; create it with <see cref="NewBuilder"/>.
    /// Each method changes the builder and returns it, so the calls chain. The builder is not thread-safe.
    /// It never shows the credentials it holds.
    /// </summary>
    public sealed class Builder
    {
        private string? address;
        private string? userName;
        private string? password;
        private string? authToken;
        private HistoryEndpointCompression compression = HistoryEndpointCompression.Zip;
        private HistoryEndpointFormat format = HistoryEndpointFormat.Binary;
        private int? connectTimeout;
        private int? readTimeout;

        internal Builder()
        {
        }

        /// <summary>
        /// Sets the address of the service without the query, such as <c>https://tools.dxfeed.com/candledata</c>;
        /// it is required. The query of each request is appended to it.
        /// </summary>
        /// <param name="address">The address.</param>
        /// <returns>This builder.</returns>
        public Builder WithAddress(string address)
        {
            this.address = address;
            return this;
        }

        /// <summary>
        /// Sets the user name of the basic authentication.
        /// </summary>
        /// <param name="userName">The user name, or <c>null</c> to clear it.</param>
        /// <returns>This builder.</returns>
        public Builder WithUserName(string? userName)
        {
            this.userName = userName;
            return this;
        }

        /// <summary>
        /// Sets the password of the basic authentication.
        /// </summary>
        /// <param name="password">The password, or <c>null</c> to clear it.</param>
        /// <returns>This builder.</returns>
        public Builder WithPassword(string? password)
        {
            this.password = password;
            return this;
        }

        /// <summary>
        /// Sets the authentication token, which the requests send in the <c>Authorization: Bearer</c> header.
        /// A token that is set and not empty takes the place of the basic authentication.
        /// </summary>
        /// <param name="authToken">The token, or <c>null</c> to clear it.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentException">If the token has a control character, such as the line break at the end
        /// of a file it was read from: an HTTP header cannot carry it.</exception>
        public Builder WithAuthToken(string? authToken)
        {
            this.authToken = CheckHeaderValue(authToken);
            return this;
        }

        /// <summary>
        /// Sets the credentials from an <see cref="AuthToken"/>: the user name and the password of a
        /// <see cref="AuthToken.BasicScheme"/> token, or the value of a <see cref="AuthToken.BearerScheme"/> token.
        /// The token replaces the credentials of the other scheme that were set before.
        /// </summary>
        /// <param name="authToken">The token, or <c>null</c> to clear the authentication token.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentException">If the token has another scheme, which the service does not take, or
        /// the value of a <see cref="AuthToken.BearerScheme"/> token has a control character.</exception>
        public Builder WithAuthToken(AuthToken? authToken)
        {
            if (authToken == null)
            {
                this.authToken = null;
                return this;
            }

            var scheme = authToken.Scheme;
            if (string.Equals(scheme, AuthToken.BasicScheme, StringComparison.OrdinalIgnoreCase))
            {
                userName = authToken.User;
                password = authToken.Password;
                this.authToken = null;
                return this;
            }

            if (string.Equals(scheme, AuthToken.BearerScheme, StringComparison.OrdinalIgnoreCase))
            {
                this.authToken = CheckHeaderValue(authToken.Value);
                userName = null;
                password = null;
                return this;
            }

            throw new ArgumentException(
                $"The history endpoint takes a token of the {AuthToken.BasicScheme} or the {AuthToken.BearerScheme} " +
                "scheme only.",
                nameof(authToken));
        }

        /// <summary>
        /// Sets the compression of the data that the service sends.
        /// </summary>
        /// <param name="compression">The compression.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">If the value is not one of the enum.</exception>
        public Builder WithCompression(HistoryEndpointCompression compression)
        {
            if (!IsDefined(compression))
            {
                throw new ArgumentOutOfRangeException(nameof(compression), compression, "Unknown compression.");
            }

            this.compression = compression;
            return this;
        }

        /// <summary>
        /// Sets the format of the data that the service sends.
        /// </summary>
        /// <param name="format">The format.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">If the value is not one of the enum.</exception>
        public Builder WithFormat(HistoryEndpointFormat format)
        {
            if (!IsDefined(format))
            {
                throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown format.");
            }

            this.format = format;
            return this;
        }

        /// <summary>
        /// Sets how long a request waits for the connection to the service. Without it the timeout is 30 seconds.
        /// </summary>
        /// <param name="timeout">The timeout, which is rounded up to a whole millisecond;
        /// <see cref="Timeout.InfiniteTimeSpan"/> for no timeout.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">If the timeout is zero, negative (except
        /// <see cref="Timeout.InfiniteTimeSpan"/>) or longer than <see cref="int.MaxValue"/> milliseconds.</exception>
        /// <exception cref="NotSupportedException">If the Graal Native SDK library is older than 3.21.0.</exception>
        public Builder WithConnectTimeout(TimeSpan timeout)
        {
            var milliseconds = ToMilliseconds(timeout);
            HistoryEndpointBuilderHandle.RequireRequestControl();
            connectTimeout = milliseconds;
            return this;
        }

        /// <summary>
        /// Sets how long a request waits while the service sends nothing: for the start of the response and for each
        /// next part of it. It does not limit the time of the whole request. Without it the timeout is 60 seconds.
        /// </summary>
        /// <param name="timeout">The timeout, which is rounded up to a whole millisecond;
        /// <see cref="Timeout.InfiniteTimeSpan"/> for no timeout.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">If the timeout is zero, negative (except
        /// <see cref="Timeout.InfiniteTimeSpan"/>) or longer than <see cref="int.MaxValue"/> milliseconds.</exception>
        /// <exception cref="NotSupportedException">If the Graal Native SDK library is older than 3.21.0.</exception>
        public Builder WithReadTimeout(TimeSpan timeout)
        {
            var milliseconds = ToMilliseconds(timeout);
            HistoryEndpointBuilderHandle.RequireRequestControl();
            readTimeout = milliseconds;
            return this;
        }

        /// <summary>
        /// Creates an endpoint with the current settings; later changes of the builder do not affect it.
        /// Dispose the endpoint when it is no longer needed.
        /// </summary>
        /// <returns>The new endpoint.</returns>
        /// <exception cref="InvalidOperationException">If the address is not set or empty.</exception>
        /// <exception cref="JavaException">If the native call failed.</exception>
        public HistoryEndpoint Build()
        {
            if (string.IsNullOrEmpty(address))
            {
                throw new InvalidOperationException("The address of the history endpoint is not set.");
            }

            var handle = HistoryEndpointBuilderHandle.Create();
            try
            {
                handle.WithAddress(address!);
                if (userName != null)
                {
                    handle.WithUserName(userName);
                }

                if (password != null)
                {
                    handle.WithPassword(password);
                }

                if (authToken != null)
                {
                    handle.WithAuthToken(authToken);
                }

                handle.WithCompression((int)compression);
                handle.WithFormat((int)format);
                if (connectTimeout != null)
                {
                    handle.WithConnectTimeout(connectTimeout.Value);
                }

                if (readTimeout != null)
                {
                    handle.WithReadTimeout(readTimeout.Value);
                }

                return new HistoryEndpoint(handle, Credentials.Hide(address)!, compression, format);
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        // The HTTP client of the SDK would reject such a token with a message that shows it.
        private static string? CheckHeaderValue(string? authToken)
        {
            foreach (var c in authToken ?? string.Empty)
            {
                if (char.IsControl(c))
                {
                    throw new ArgumentException(
                        "The authentication token has a control character, such as a line break.",
                        nameof(authToken));
                }
            }

            return authToken;
        }

        // The SDK takes 0 for no timeout.
        private static int ToMilliseconds(TimeSpan timeout)
        {
            if (timeout == Timeout.InfiniteTimeSpan)
            {
                return 0;
            }

            if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMilliseconds(int.MaxValue))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeout),
                    timeout,
                    "The timeout must be positive and at most int.MaxValue milliseconds, or Timeout.InfiniteTimeSpan.");
            }

            return (int)((timeout.Ticks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond);
        }

        private static bool IsDefined<T>(T value)
            where T : struct, Enum =>
#if NET5_0_OR_GREATER
            Enum.IsDefined(value);
#else
            Enum.IsDefined(typeof(T), value);
#endif
    }
}
