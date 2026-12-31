// <copyright file="HistoryEndpointTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Auth;
using DxFeed.Graal.Net.Events;
using DxFeed.Graal.Net.Events.Candles;
using DxFeed.Graal.Net.Events.Market;
using DxFeed.Graal.Net.Native.CandleWebService;
using DxFeed.Graal.Net.Native.ErrorHandling;

namespace DxFeed.Graal.Net.Tests.Api;

/// <summary>
/// Tests of <see cref="HistoryEndpoint"/> against a loopback stub of the candle web service, without a network.
/// </summary>
[TestFixture]
public class HistoryEndpointTest
{
    private const string Password = "pa55-w0rd-Secret";
    private const string Token = "t0ken-Secret";
    private const string UserInfoPassword = "u1-Secret";

    // 2024-01-02T03:04:05Z and an hour later.
    private static readonly DateTimeOffset From = new(2024, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly DateTimeOffset To = From.AddHours(1);

    // The service answers with the record Candle. A publisher writes a plain daily candle as the record Trade.Day,
    // but a candle of a period without a record of its own as the record Candle, so the stub uses such a symbol.
    private static readonly CandleSymbol CandleSymbolOfTest = CandleSymbol.ValueOf("AAPL{=13m}");

    // The limit of a wait for something that comes at once on a machine that is not loaded.
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    private string tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "HistoryEndpointTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(tempDir, true);
        }
        catch (IOException)
        {
            // A tape file may still be held by the endpoint that wrote it; the temp folder is cleaned later.
        }
    }

    [Test]
    public void TheBuilderHasTheDefaultsOfTheSdk()
    {
        using var endpoint = HistoryEndpoint.NewBuilder().WithAddress("http://127.0.0.1:1/candledata").Build();
        Assert.Multiple(() =>
        {
            Assert.That(endpoint.Compression, Is.EqualTo(HistoryEndpointCompression.Zip));
            Assert.That(endpoint.Format, Is.EqualTo(HistoryEndpointFormat.Binary));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    public void BuildRequiresTheAddress(string? address)
    {
        var builder = HistoryEndpoint.NewBuilder().WithUserName("user");
        if (address != null)
        {
            builder.WithAddress(address);
        }

        Assert.Throws<InvalidOperationException>(() => builder.Build());
    }

    [Test]
    public void AnUnknownCompressionOrFormatIsRejected()
    {
        var builder = HistoryEndpoint.NewBuilder();
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithCompression((HistoryEndpointCompression)3));
            Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithFormat((HistoryEndpointFormat)(-1)));
        });
    }

    [Test]
    public void LaterChangesOfTheBuilderDoNotAffectTheEndpoint()
    {
        var builder = HistoryEndpoint.NewBuilder().WithAddress("http://127.0.0.1:1/candledata");
        using var endpoint = builder.Build();
        builder.WithCompression(HistoryEndpointCompression.None).WithFormat(HistoryEndpointFormat.Text);
        Assert.Multiple(() =>
        {
            Assert.That(endpoint.Compression, Is.EqualTo(HistoryEndpointCompression.Zip));
            Assert.That(endpoint.Format, Is.EqualTo(HistoryEndpointFormat.Binary));
        });
    }

    [Test]
    public void ToStringHidesTheUserInfoOfTheAddress()
    {
        using var endpoint = HistoryEndpoint.NewBuilder()
            .WithAddress($"http://user:{UserInfoPassword}@127.0.0.1:1/candledata")
            .WithPassword(Password)
            .WithAuthToken(Token)
            .Build();
        var text = endpoint.ToString();
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("127.0.0.1:1/candledata").And.Contain("Zip").And.Contain("Binary"));
            AssertNoSecret(text);
            Assert.That(text, Does.Not.Contain("user:"));
        });
    }

    [TestCase(HistoryEndpointFormat.Text, HistoryEndpointCompression.None)]
    [TestCase(HistoryEndpointFormat.Text, HistoryEndpointCompression.Gzip)]
    [TestCase(HistoryEndpointFormat.Binary, HistoryEndpointCompression.None)]
    [TestCase(HistoryEndpointFormat.Binary, HistoryEndpointCompression.Zip)]
    [TestCase(HistoryEndpointFormat.Binary, HistoryEndpointCompression.Gzip)]
    public void CandlesComeBackTyped(HistoryEndpointFormat format, HistoryEndpointCompression compression)
    {
        var body = Compress(WriteTape(format, Candles()), compression);
        using var service = new ServiceStub(_ => (200, body));
        using var endpoint = Build(service, format, compression);

        var candles = endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);

        Assert.That(candles, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(candles.Select(c => c.EventSymbol), Is.All.EqualTo(CandleSymbolOfTest.ToString()));
            Assert.That(candles.Select(c => c.Time), Is.EqualTo(new[] { From.ToUnixTimeMilliseconds(), To.ToUnixTimeMilliseconds() }));
            Assert.That(candles.Select(c => c.Close), Is.EqualTo(new[] { 101.5, 102.25 }));
            var query = service.Requests.Single().Query;
            Assert.That(query["records"], Is.EqualTo("Candle"));
            Assert.That(query["symbols"], Is.EqualTo("AAPL{=13m}"));
            Assert.That(query["format"], Is.EqualTo(format.ToString().ToLowerInvariant()));
            Assert.That(query["compression"], Is.EqualTo(compression.ToString().ToLowerInvariant()));
        });
    }

    [Test]
    public void TimeAndSalesComeBackTyped()
    {
        var body = WriteTape(HistoryEndpointFormat.Binary, TimeAndSales());
        using var service = new ServiceStub(_ => (200, body));
        using var endpoint = Build(service, HistoryEndpointFormat.Binary, HistoryEndpointCompression.None);

        var events = endpoint.GetTimeSeries<TimeAndSale>("IBM", From.ToUnixTimeMilliseconds(), To.ToUnixTimeMilliseconds());

        Assert.Multiple(() =>
        {
            Assert.That(events.Select(e => e.EventSymbol), Is.EqualTo(new[] { "IBM", "IBM" }));
            Assert.That(events.Select(e => e.Price), Is.EqualTo(new[] { 150.0, 151.0 }));
            Assert.That(service.Requests.Single().Query["records"], Is.EqualTo("TimeAndSale"));
        });
    }

    [Test]
    public void AnEmptyResponseGivesAnEmptyList()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Build(service, HistoryEndpointFormat.Text, HistoryEndpointCompression.None);
        Assert.That(endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To), Is.Empty);
    }

    [TestCase("A&B")]
    [TestCase("A#B")]
    [TestCase("A B")]
    public void ASymbolWithSpecialCharactersIsSentEncoded(string symbol)
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Build(service, HistoryEndpointFormat.Text, HistoryEndpointCompression.None);
        endpoint.GetTimeSeries<TimeAndSale>(symbol, From, To);
        Assert.That(service.Requests.Single().Query["symbols"], Is.EqualTo(symbol));
    }

    /// <summary>
    /// Pins the time zone of the range: the SDK formats it in the local time zone of the process and does not
    /// name the zone, so the service reads it in its own zone. When the SDK sends the zone, this test shows it.
    /// </summary>
    [Test]
    public void TheRangeIsSentInTheLocalTimeZoneWithoutTheZone()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Build(service, HistoryEndpointFormat.Text, HistoryEndpointCompression.None);
        endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        var query = service.Requests.Single().Query;
        Assert.Multiple(() =>
        {
            Assert.That(query["start"], Is.EqualTo(LocalTimeOfSdk(From)));
            Assert.That(query["stop"], Is.EqualTo(LocalTimeOfSdk(To)));
        });
    }

    [Test]
    public void UserAndPasswordGoAsBasicAuthorization()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Builder(service).WithUserName("user").WithPassword(Password).Build();
        endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        Assert.That(
            service.Requests.Single().Authorization,
            Is.EqualTo("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:" + Password))));
    }

    [Test]
    public void TheTokenGoesAsBearerAuthorization()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Builder(service).WithAuthToken(Token).Build();
        endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        Assert.That(service.Requests.Single().Authorization, Is.EqualTo("Bearer " + Token));
    }

    [Test]
    public void AnAuthTokenSetsTheCredentialsOfItsScheme()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using (var basic = Builder(service).WithAuthToken(AuthToken.CreateBasicToken("user", Password)).Build())
        {
            basic.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        }

        using (var bearer = Builder(service).WithAuthToken(AuthToken.CreateBearerToken(Token)).Build())
        {
            bearer.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                service.Requests[0].Authorization,
                Is.EqualTo("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:" + Password))));
            Assert.That(service.Requests[1].Authorization, Is.EqualTo("Bearer " + Token));
            Assert.Throws<ArgumentException>(() =>
                HistoryEndpoint.NewBuilder().WithAuthToken(AuthToken.CreateCustomToken("Digest", "x")));
        });
    }

    [Test]
    public void AnAuthTokenReplacesTheCredentialsOfTheOtherScheme()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using (var basic = Builder(service)
                   .WithAuthToken(AuthToken.CreateBearerToken(Token))
                   .WithAuthToken(AuthToken.CreateBasicToken("user", Password))
                   .Build())
        {
            basic.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        }

        using (var bearer = Builder(service)
                   .WithAuthToken(AuthToken.CreateBasicToken("user", Password))
                   .WithAuthToken(AuthToken.CreateBearerToken(Token))
                   .Build())
        {
            bearer.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To);
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                service.Requests[0].Authorization,
                Is.EqualTo("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:" + Password))));
            Assert.That(service.Requests[1].Authorization, Is.EqualTo("Bearer " + Token));
        });
    }

    [Test]
    public void AnErrorOfTheServiceThrowsWithoutTheCredentials()
    {
        using var service = new ServiceStub(_ => (401, Encoding.ASCII.GetBytes("denied")));
        using var endpoint = Builder(service).WithUserName("user").WithPassword(Password).WithAuthToken(Token).Build();
        var e = Assert.Throws<JavaException>(() => endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To))!;
        AssertNoSecret(e);
    }

    [TestCase("\n")]
    [TestCase("\r\n")]
    [TestCase("\0")]
    public void ATokenWithAControlCharacterIsRejectedWithoutShowingIt(string end)
    {
        // The Java HTTP client rejects such a header with a message that has the token in clear text.
        var builder = HistoryEndpoint.NewBuilder().WithAddress("http://127.0.0.1:1/candledata");
        Assert.Multiple(() =>
        {
            AssertNoSecret(Assert.Throws<ArgumentException>(() => builder.WithAuthToken(Token + end))!.ToString());
            AssertNoSecret(Assert.Throws<ArgumentException>(
                () => builder.WithAuthToken(AuthToken.CreateBearerToken(Token + end)))!.ToString());
        });
    }

    [Test]
    public void AnUnreachableServiceThrowsWithoutTheCredentials()
    {
        var port = TestNetwork.GetFreePort();
        using var endpoint = HistoryEndpoint.NewBuilder()
            .WithAddress($"http://user:{UserInfoPassword}@127.0.0.1:{port}/candledata")
            .WithUserName("user")
            .WithPassword(Password)
            .WithAuthToken(Token)
            .Build();
        var e = Assert.Throws<JavaException>(() => endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To))!;
        AssertNoSecret(e);
    }

    [Test]
    public void WrongArgumentsThrowWithoutARequest()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Builder(service).Build();
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => endpoint.GetTimeSeries<Candle>(null!, From, To));
            Assert.Throws<ArgumentException>(() => endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, To, From));
            Assert.Throws<ArgumentNullException>(() => endpoint.GetTimeSeriesAsync<Candle>(null!, From, To));
            Assert.Throws<ArgumentException>(() => endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, To, From));
            Assert.Throws<ArgumentException>(() =>
                endpoint.GetTimeSeries<CandleWithoutEventCode>(CandleSymbolOfTest, From, To));
            Assert.Throws<ArgumentException>(() =>
                endpoint.GetTimeSeriesAsync<CandleWithoutEventCode>(CandleSymbolOfTest, From, To));
        });
        Assert.That(service.Requests, Is.Empty);
    }

    [Test]
    public async Task ADisposeAfterTheAsyncCallDoesNotStopTheRequest()
    {
        using var answer = new ManualResetEventSlim();
        using var service = new ServiceStub(_ =>
        {
            answer.Wait(TimeSpan.FromSeconds(30));
            return (200, Array.Empty<byte>());
        });
        var endpoint = Builder(service).Build();
        var task = endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To);
        endpoint.Dispose();
        answer.Set();

        Assert.That(await task.ConfigureAwait(false), Is.Empty);
    }

    [Test]
    public void ADisposedEndpointThrows()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        var endpoint = Builder(service).Build();
        endpoint.Dispose();
        endpoint.Dispose();
        Assert.Multiple(() =>
        {
            Assert.Throws<ObjectDisposedException>(() => endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To));
            Assert.Throws<ObjectDisposedException>(() => endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To));
        });
    }

    [Test]
    public async Task TheAsyncRequestReturnsTheEvents()
    {
        var body = WriteTape(HistoryEndpointFormat.Binary, Candles());
        using var service = new ServiceStub(_ => (200, body));
        using var endpoint = Build(service, HistoryEndpointFormat.Binary, HistoryEndpointCompression.None);
        var candles = await endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To);
        Assert.That(candles, Has.Count.EqualTo(2));
    }

    [Test]
    public void TheAsyncRequestFailsWithTheErrorOfTheService()
    {
        using var service = new ServiceStub(_ => (500, Array.Empty<byte>()));
        using var endpoint = Builder(service).WithPassword(Password).Build();
        var e = Assert.ThrowsAsync<JavaException>(() =>
            endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To))!;
        AssertNoSecret(e);
    }

    [Test]
    public void AnAlreadyCancelledTokenMakesNoRequest()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Builder(service).Build();
        var task = endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To, new CancellationToken(true));
        Assert.Multiple(() =>
        {
            Assert.That(task.IsCanceled, Is.True);
            Assert.That(service.Requests, Is.Empty);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ACancellationEndsTheTaskAndClosesTheConnection(bool isResponseStarted)
    {
        var body = WriteTape(HistoryEndpointFormat.Text, Candles());
        using var service = new ServiceStub(_ => isResponseStarted ? (200, body) : null) { NeverEnds = true };
        using var endpoint = Builder(service).Build();
        using var cancellation = new CancellationTokenSource();
        var task = endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To, cancellation.Token);
        Assert.That(service.WaitForHeld(1, Wait), Is.True, "no request reached the service");
        if (isResponseStarted)
        {
            // Lets the request read the part of the response that has come; it then waits for the rest.
            Thread.Sleep(200);
        }

        Assert.Multiple(() =>
        {
            Assert.That(task.IsCompleted, Is.False, "the task completed before the response ended");
            Assert.That(service.ClosedByClient, Is.Zero, "the request ended before the cancellation");
        });

        var stopwatch = Stopwatch.StartNew();
        cancellation.Cancel();
        Assert.That(() => task.IsCanceled, Is.True.After(5000, 10));
        Assert.That(service.WaitForClosedByClient(1, TimeSpan.FromSeconds(10)), Is.True, "the connection stays open");
        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(15)));
        var e = Assert.CatchAsync<OperationCanceledException>(() => task)!;
        Assert.That(e.CancellationToken, Is.EqualTo(cancellation.Token));
    }

    [Test]
    public async Task CancelledRequestsFreeTheirPlacesForOthers()
    {
        // The SDK runs at most 16 requests at once; the others wait for a thread, and are cancelled too.
        const int threads = 16;
        const int count = 40;
        var isHeld = true;
        using var service = new ServiceStub(_ => Volatile.Read(ref isHeld) ? null : (200, Array.Empty<byte>()));
        using var endpoint = Builder(service).Build();
        using var cancellation = new CancellationTokenSource();
        var held = Enumerable.Range(0, count)
            .Select(_ => endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To, cancellation.Token))
            .ToList();
        Assert.That(service.WaitForHeld(threads, Wait), Is.True, "the requests do not take all the threads");
        cancellation.Cancel();
        Assert.That(() => held.All(task => task.IsCanceled), Is.True.After(5000, 10));

        Volatile.Write(ref isHeld, false);
        var others = Task.WhenAll(Enumerable.Range(0, count)
            .Select(_ => endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To)));
        Assert.That(await Task.WhenAny(others, Task.Delay(Wait)), Is.SameAs(others), "the requests do not complete");
        Assert.That(await others, Has.Length.EqualTo(count).And.All.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TheReadTimeoutFailsARequestWithoutAnAnswer(bool isAsync)
    {
        using var service = new ServiceStub(_ => null);
        using var endpoint = Builder(service)
            .WithUserName("user")
            .WithPassword(Password)
            .WithReadTimeout(TimeSpan.FromMilliseconds(300))
            .Build();
        var stopwatch = Stopwatch.StartNew();
        var e = isAsync
            ? Assert.ThrowsAsync<JavaException>(() =>
                endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To))!
            : Assert.Throws<JavaException>(() => endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To))!;
        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(30)), "the default timeout is 60 seconds");
        AssertNoSecret(e);
    }

    [Test]
    public async Task ARequestWithinTheTimeoutsReturnsTheEvents()
    {
        var body = WriteTape(HistoryEndpointFormat.Text, Candles());
        using var service = new ServiceStub(_ => (200, body));
        var timeouts = new[]
        {
            TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(int.MaxValue), Timeout.InfiniteTimeSpan,
        };
        foreach (var timeout in timeouts)
        {
            using var endpoint = Builder(service).WithConnectTimeout(timeout).WithReadTimeout(timeout).Build();
            var candles = await endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, From, To);
            Assert.Multiple(() =>
            {
                Assert.That(candles, Has.Count.EqualTo(2));
                Assert.That(endpoint.GetTimeSeries<Candle>(CandleSymbolOfTest, From, To), Has.Count.EqualTo(2));
            });
        }
    }

    [Test]
    public void AWrongTimeoutIsRejected()
    {
        var builder = HistoryEndpoint.NewBuilder();
        var timeouts = new[]
        {
            TimeSpan.Zero, TimeSpan.FromMilliseconds(-2), TimeSpan.FromTicks(-1), TimeSpan.MinValue,
            TimeSpan.FromTicks((int.MaxValue * TimeSpan.TicksPerMillisecond) + 1), TimeSpan.MaxValue,
        };
        Assert.Multiple(() =>
        {
            foreach (var timeout in timeouts)
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithConnectTimeout(timeout), $"{timeout}");
                Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithReadTimeout(timeout), $"{timeout}");
            }
        });
    }

    [Test]
    public void ALibraryWithoutTheFunctionsIsTold()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                HistoryEndpointBuilderHandle.HasRequestControl(() => throw new EntryPointNotFoundException()),
                Is.False);
            Assert.That(HistoryEndpointBuilderHandle.HasRequestControl(() => { }), Is.True);
            Assert.That(HistoryEndpointBuilderHandle.RequestControlNotSupported().Message, Does.Contain("3.21.0"));
        });
    }

    [Test]
    public async Task ParallelRequestsOfOneEndpointSendTheirOwnRanges()
    {
        using var service = new ServiceStub(_ => (200, Array.Empty<byte>()));
        using var endpoint = Builder(service).Build();
        var starts = Enumerable.Range(0, 16).Select(i => From.AddDays(i)).ToList();

        await Task.WhenAll(starts.Select(start =>
            endpoint.GetTimeSeriesAsync<Candle>(CandleSymbolOfTest, start, start.AddHours(1))));

        Assert.That(
            service.Requests.Select(r => r.Query["start"]),
            Is.EquivalentTo(starts.Select(LocalTimeOfSdk)));
    }

    private static string LocalTimeOfSdk(DateTimeOffset time) =>
        time.ToLocalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    private static HistoryEndpoint.Builder Builder(ServiceStub service) =>
        HistoryEndpoint.NewBuilder()
            .WithAddress(service.Address)
            .WithFormat(HistoryEndpointFormat.Text)
            .WithCompression(HistoryEndpointCompression.None);

    private static HistoryEndpoint Build(
        ServiceStub service,
        HistoryEndpointFormat format,
        HistoryEndpointCompression compression) =>
        HistoryEndpoint.NewBuilder()
            .WithAddress(service.Address)
            .WithFormat(format)
            .WithCompression(compression)
            .Build();

    private static IEventType[] Candles() => new IEventType[]
    {
        new Candle(CandleSymbolOfTest) { Time = From.ToUnixTimeMilliseconds(), Open = 100, Close = 101.5 },
        new Candle(CandleSymbolOfTest) { Time = To.ToUnixTimeMilliseconds(), Open = 101.5, Close = 102.25 },
    };

    private static IEventType[] TimeAndSales() => new IEventType[]
    {
        new TimeAndSale("IBM") { Time = From.ToUnixTimeMilliseconds(), Price = 150, Size = 7 },
        new TimeAndSale("IBM") { Time = From.ToUnixTimeMilliseconds() + 1000, Price = 151, Size = 3 },
    };

    private static void AssertNoSecret(string? text) =>
        Assert.That(
            text ?? string.Empty,
            Does.Not.Contain(Password).And.Not.Contain(Token).And.Not.Contain(UserInfoPassword));

    private static void AssertNoSecret(JavaException e)
    {
        AssertNoSecret(e.Message);
        AssertNoSecret(e.JavaStackTrace);
        AssertNoSecret(e.ToString());
    }

    private static byte[] Compress(byte[] data, HistoryEndpointCompression compression)
    {
        using var output = new MemoryStream();
        switch (compression)
        {
            case HistoryEndpointCompression.None:
                return data;
            case HistoryEndpointCompression.Gzip:
                using (var gzip = new GZipStream(output, CompressionMode.Compress, true))
                {
                    gzip.Write(data, 0, data.Length);
                }

                break;
            case HistoryEndpointCompression.Zip:
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                using (var entry = zip.CreateEntry("data").Open())
                {
                    entry.Write(data, 0, data.Length);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(compression), compression, null);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Writes the events with a publisher endpoint to a tape file of the format: the data the service sends.
    /// </summary>
    private byte[] WriteTape(HistoryEndpointFormat format, IEventType[] events)
    {
        var file = Path.Combine(tempDir, Guid.NewGuid().ToString("N") + ".tape");
        using (var endpoint = DXEndpoint.NewBuilder()
                   .WithRole(DXEndpoint.Role.Publisher)
                   // Without a subscription a publisher drops its events; the wildcard subscribes the tape to them.
                   .WithProperty(DXEndpoint.DXFeedWildcardEnableProperty, "true")
                   .Build())
        {
            // A tape saves raw data by default, which a parser hands to the ticker, stream and history consumers
            // in turn, so every event would come back three times; the service sends history data.
            endpoint.Connect($"tape:{file}[format={format.ToString().ToLowerInvariant()},saveAs=HISTORY_DATA]");
            endpoint.GetPublisher().PublishEvents(events);
            endpoint.AwaitProcessed();
            endpoint.CloseAndAwaitTermination();
        }

        return File.ReadAllBytes(file);
    }

    /// <summary>
    /// A candle without an <see cref="EventCodeAttribute"/> of its own, which the endpoint cannot request.
    /// </summary>
    private sealed class CandleWithoutEventCode : Candle
    {
    }

    /// <summary>
    /// A loopback HTTP server that plays the candle web service: it records each request and answers it with
    /// the status and the body its handler returns, or holds it when the handler returns <c>null</c>. A held
    /// connection stays open until the client closes it or the server is disposed.
    /// </summary>
    private sealed class ServiceStub : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly Func<Request, (int Status, byte[] Body)?> handler;
        private readonly ConcurrentQueue<Request> requests = new();
        private readonly ConcurrentBag<Socket> clients = new();
        private readonly CancellationTokenSource stop = new();
        private int held;
        private int closedByClient;

        public ServiceStub(Func<Request, (int Status, byte[] Body)?> handler)
        {
            this.handler = handler;
            listener.Start();
            Address = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/candledata";
            StartThread(Accept);
        }

        public string Address { get; }

        /// <summary>
        /// Gets or sets a value indicating whether an answer promises more bytes than its body has, and is then held.
        /// </summary>
        public bool NeverEnds { get; set; }

        /// <summary>
        /// Gets the number of the held connections that the client has closed.
        /// </summary>
        public int ClosedByClient => Volatile.Read(ref closedByClient);

        public List<Request> Requests => requests.ToList();

        public bool WaitForRequests(int count, TimeSpan timeout) =>
            SpinWait.SpinUntil(() => requests.Count >= count, timeout);

        public bool WaitForHeld(int count, TimeSpan timeout) =>
            SpinWait.SpinUntil(() => Volatile.Read(ref held) >= count, timeout);

        public bool WaitForClosedByClient(int count, TimeSpan timeout) =>
            SpinWait.SpinUntil(() => ClosedByClient >= count, timeout);

        public void Dispose()
        {
            stop.Cancel();
            listener.Stop();
            foreach (var client in clients)
            {
                client.Dispose();
            }

            stop.Dispose();
        }

        // A held connection keeps its thread, and under a high CPU load the thread pool adds no threads: the threads of
        // the server are its own.
        private static void StartThread(Action action) =>
            new Thread(() => action()) { IsBackground = true }.Start();

        private void Accept()
        {
            while (!stop.IsCancellationRequested)
            {
                Socket client;
                try
                {
                    client = listener.AcceptSocket();
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    // The listener is stopped.
                    return;
                }

                clients.Add(client);
                StartThread(() => Serve(client));
            }
        }

        // A client can have the whole answer, and its test can dispose the server, before this method ends. A socket then
        // throws ObjectDisposedException, while the Client of a TcpClient becomes null.
        private void Serve(Socket client)
        {
            try
            {
                using var stream = new NetworkStream(client);
                var request = ReadRequest(stream);
                requests.Enqueue(request);
                var answer = handler(request);
                if (answer == null)
                {
                    Hold(stream);
                    return;
                }

                var (status, body) = answer.Value;
                var head = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {status} Status\r\nContent-Length: {body.Length + (NeverEnds ? 1 : 0)}\r\n" +
                    "Content-Type: application/octet-stream\r\nConnection: close\r\n\r\n");
                stream.Write(head, 0, head.Length);
                stream.Write(body, 0, body.Length);
                stream.Flush();
                if (NeverEnds)
                {
                    Hold(stream);
                    return;
                }

                client.Shutdown(SocketShutdown.Send);
            }
            catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
            {
                // The client went away.
            }
        }

        // The client sends nothing after the request, so a read ends only when the connection is closed.
        private void Hold(Stream stream)
        {
            Interlocked.Increment(ref held);
            try
            {
                _ = stream.ReadByte();
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // The connection was reset.
            }

            if (!stop.IsCancellationRequested)
            {
                Interlocked.Increment(ref closedByClient);
            }
        }

        private static Request ReadRequest(Stream stream)
        {
            var bytes = new List<byte>();
            while (!EndsWithEmptyLine(bytes))
            {
                var b = stream.ReadByte();
                if (b < 0)
                {
                    throw new EndOfStreamException();
                }

                bytes.Add((byte)b);
            }

            var lines = Encoding.ASCII.GetString(bytes.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var target = lines[0].Split(' ')[1];
            var query = new Dictionary<string, string>();
            var at = target.IndexOf('?');
            if (at >= 0)
            {
                foreach (var pair in target.Substring(at + 1).Split('&'))
                {
                    var eq = pair.IndexOf('=');
                    query[Uri.UnescapeDataString(pair.Substring(0, eq))] = Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' '));
                }
            }

            var authorization = lines
                .Where(line => line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase))
                .Select(line => line.Substring("Authorization:".Length).Trim())
                .FirstOrDefault();
            return new Request(query, authorization);
        }

        private static bool EndsWithEmptyLine(List<byte> bytes)
        {
            var n = bytes.Count;
            return n >= 4 && bytes[n - 4] == '\r' && bytes[n - 3] == '\n' && bytes[n - 2] == '\r' && bytes[n - 1] == '\n';
        }
    }

    /// <summary>
    /// A request that reached the stub: the parameters of its query and its <c>Authorization</c> header.
    /// </summary>
    private sealed class Request
    {
        public Request(IReadOnlyDictionary<string, string> query, string? authorization)
        {
            Query = query;
            Authorization = authorization;
        }

        public IReadOnlyDictionary<string, string> Query { get; }

        public string? Authorization { get; }
    }
}
