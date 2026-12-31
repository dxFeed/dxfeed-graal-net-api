<picture>
 <source media="(prefers-color-scheme: dark)" srcset="docs/images/logo_dark.svg">
 <img alt="light" src="docs/images/logo_light.svg">
</picture>

This package provides access to [dxFeed market data](https://dxfeed.com/market-data/).
The library is built as a language-specific wrapper over
the [dxFeed Graal Native](https://github.com/dxFeed/dxfeed-graal-native-sdk) library,
which was compiled with [GraalVM Native Image](https://www.graalvm.org/latest/reference-manual/native-image/)
and [dxFeed Java API](https://docs.dxfeed.com/dxfeed/api/overview-summary.html) (our flagman API).

:information_source: If you already use [dxFeed .NET API](https://github.com/dxFeed/dxfeed-net-api), please see
the [Overview](#overview) section.<br>

[![Graal Native SDK](https://img.shields.io/badge/Graal%20Native%20SDK-v4.0.0-yellow)](https://www.nuget.org/packages/DxFeed.Graal.Native/4.0.0)
![Build](https://github.com/dxFeed/dxfeed-graal-net-api/actions/workflows/build.yml/badge.svg)
![CodeQL](https://github.com/dxFeed/dxfeed-graal-net-api/actions/workflows/codeql.yml/badge.svg)
![Platform](https://img.shields.io/badge/platform-win--x64%20%7C%20linux--x64%20%7C%20osx--arm64-lightgrey)
[![NET](https://img.shields.io/badge/.NET_version-netstandard2.0%20%7C%20net8.0%20%7C%20net10.0-blueviolet)](https://dotnet.microsoft.com/en-us/)
[![Release](https://img.shields.io/github/v/release/dxFeed/dxfeed-graal-net-api)](https://github.com/dxFeed/dxfeed-graal-net-api/releases/latest)
[![NuGet](https://img.shields.io/nuget/v/DxFeed.Graal.Net)](https://www.nuget.org/packages/DxFeed.Graal.Net/)
[![License](https://img.shields.io/badge/license-MPL--2.0-orange)](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/LICENSE)

## Table of Contents

- [Overview](#overview)
    * [Reasons for the New .NET API Repository](#reasons-for-the-new-net-api-repository)
    * [Benefits of the New Version](#benefits-of-the-new-version)
    * [Milestones](#milestones)
    * [Migration](#migration)
    * [Implementation Details](#implementation-details)
    * [Architectural Restrictions and Other Limitations in the Old Version](#architectural-restrictions-and-other-limitations-of-the-old-version)
- [Documentation](#documentation)
- [Requirements](#requirements)
- [Installation](#installation)
    * [Native library build variants](#native-library-build-variants)
- [Usage](#usage)
    * [How to connect to QD endpoint](#how-to-connect-to-qd-endpoint)
    * [How to connect to dxLink](#how-to-connect-to-dxlink)
    * [Authentication](#authentication)
    * [Slow consumers](#slow-consumers)
    * [Logging](#logging)
    * [Shutdown](#shutdown)
- [Tools](#tools)
    * [Diagnose](#diagnose)
    * [NetTest](#nettest)
- [Samples](#samples)
- [Current State](#current-state)
- [Dependencies](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/DEPENDENCIES.md)
- [3rd Party Licenses](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/THIRD_PARTY_LICENSES.md)

## Overview

### Reasons for the New .NET API Repository

The [old version](https://github.com/dxFeed/dxfeed-net-api) of dxFeed .NET API is built as a thin wrapper
over [dxFeed C API](https://github.com/dxFeed/dxfeed-c-api),
which has several [architectural restrictions](#architectural-restrictions-and-other-limitations-of-the-old-version)
that prevent us from providing a state-of-the-art technological solution.

### Benefits of the New Version

- :rocket: Increased performance.
- :milky_way: Wider functionality.
- :gemini: Identical programming interfaces to our best API.
- :thumbsup: Higher quality of support and service.

### Milestones

Feature development has already stopped for the [old version](https://github.com/dxFeed/dxfeed-net-api) of dxFeed .NET
API.

The old version will be considered deprecated, and at the end of 2024, we plan to end the service.
If you’re already our customer and have difficulty with a future transition, please contact us via
our [customer portal](https://jira.in.devexperts.com/servicedesk/customer/portal/1).

### Migration

To help you rewrite the existing API calls, we’ve prepared [samples](#samples) demonstrating how to work with the new
API and how several functionalities are implemented. More examples will follow. The table below shows the sample mapping
between the old and new versions.

Our support team on our [customer portal](https://jira.in.devexperts.com/servicedesk/customer/portal/1) is
ready to answer any questions and help with the transition.

#### Sample Mapping

| # | Sample                                                                                                                            | Old Version                                                                                                                           | New Version                                                       |
|:-:|:----------------------------------------------------------------------------------------------------------------------------------|:--------------------------------------------------------------------------------------------------------------------------------------|:------------------------------------------------------------------|
| 1 | How to get Instrument Profiles                                                                                                    | [dxf_ipf_connect_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_ipf_connect_sample)                         | [IpfSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/IPF/IpfSample)                                |
| 2 | How to get live updates for Instrument Profiles                                                                                   | [dxf_instrument_profile_live_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_instrument_profile_live_sample) | [IpfLiveSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/IPF/IpfLiveSample)                        |
| 3 | How to subscribe to `Order`, `SpreadOrder`, `Candle`, `TimeAndSale`, `Greeks`, `Series` snapshots                                 | [dxf_snapshot_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_snapshot_sample)                               | *Q4’2024*, please see TBD section          |
| 4 | How to subscribe to depth of market                                                                                               | [dxf_price_level_book_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_price_level_book_sample)               | [PriceLevelBookSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/UI/PriceLevelBookSample)           |
| 5 | How to receive snapshots of `TimeAndSale`, `Candle`, `Series`, `Greeks` events on a given time interval without live subscription | [dxf_simple_data_retrieving_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_simple_data_retrieving_sample)   | [FetchDailyCandlesSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Candle/FetchDailyCandlesSample) |
| 6 | How to subscribe to order snapshot with incremental updates                                                                       | [dxf_inc_order_snapshot_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_inc_order_snapshot_sample)           | [IncOrderSnapshotSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Model/IncOrderSnapshotSample)    |
| 7 | How to retrieve `Candle` data from the candle web service                                                                         | [dxf_candle_data_retrieving_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_candle_data_retrieving_sample)   | [CandleDataSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Candle/CandleDataSample)               |                                                                                         |
| 8 | How to retrieve `TimeAndSale` data from the candle web service                                                                    | [dxf_tns_data_retrieving_sample](https://github.com/dxFeed/dxfeed-net-api/tree/master/samples/dxf_tns_data_retrieving_sample)         | [CandleDataSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Candle/CandleDataSample)               |                                                                                         |

#### From v3 to v4

Version 4 removes what was obsolete and hides the types that were public only by an oversight. An application has to be
compiled again; most need no other change.

| Removed from the public API                                                                                                   | Use instead                                                                    |
|:------------------------------------------------------------------------------------------------------------------------------|:-------------------------------------------------------------------------------|
| macOS x64                                                                                                                     | v3.4.0 on an Intel Mac, the Arm64 version of .NET on Apple silicon             |
| `DXEndpoint.Executor()`                                                                                                       | `DXEndpoint.Builder.WithExecutor()`                                            |
| `DXFeed.GetLasEventIfSubscribed()`                                                                                            | `DXFeed.GetLastEventIfSubscribed()`                                            |
| `TimeSeriesTxModel<TE>.Builder.WithListener(TxModelListener<TE>)`                                                             | the overload with `TimeSeriesTxModelListener<TE>`                              |
| `AbstractTxModel<TE>.Builder<TB, TM>.WithListener(TxModelListener<TE>)`                                                       | the same method of `IndexedTxModel<TE>.Builder`                                |
| `Underlying.Expiration`                                                                                                       | `Series.Expiration` for an option series                                       |
| `AbstractTxModel<TE>.ProcessEvents()`                                                                                         | publish to a `LocalHub` endpoint; with an `InPlaceExecutor` for determinism    |
| The constructor of `GraalException`                                                                                           | none: only the library throws it                                               |
| `EventCodeAttribute`, `EventCodeNative`                                                                                       | the event types themselves; `DXEndpoint.GetEventTypes()` lists them            |
| `StringNative`, `Utf8StringMarshaler`, `IndexedEventSourceNative`, `IndexedEventSourceTypeNative`                             | none: the marshalling of the native library                                    |
| `SymbolParser`                                                                                                                | `CmdArgsUtil.ParseSymbols()`                                                   |
| `ConcurrentSet<T>`                                                                                                            | `ConcurrentDictionary<TKey, TValue>` of .NET                                   |
| `AttributeUtil`, `EnumUtil`, `BitUtil`                                                                                        | `Attribute.GetCustomAttribute()`, `Enum` and the bit operators of .NET         |
| `PlatformUtils`                                                                                                               | `RuntimeInformation` and `Environment` of .NET                                 |
| `TimeNanosUtil`                                                                                                               | the properties `Time`, `TimeNanos` and `TimeNanoPart` of the events            |

### Implementation Details

We use [GraalVM Native Image](https://www.graalvm.org/latest/reference-manual/native-image/) technology and specially
written code that *wraps* Java methods into native ones
to get dynamically linked libraries for different platforms (Linux, macOS, and Windows) based on
the [latest Java API package](https://repo.devexperts.com/service/rest/repository/browse/qd-maven/com/devexperts/qd/dxfeed-api/).

Then, the resulting dynamic link library (dxFeed Graal-native) is used through
C [ABI](https://en.wikipedia.org/wiki/Application_binary_interface) (application binary interface),
and we write programming interfaces that describe our business model (similar to Java API).

As a result, we get a full-featured, similar performance as with Java API.
Regardless of the language, writing the final application logic using API calls will be very similar (only the syntax
will be amended, *"best practices"*, specific language restrictions).

Below is a scheme of this process:

<picture>
 <source media="(prefers-color-scheme: dark)" srcset="docs/images/scheme_dark.svg">
 <img alt="light" src="docs/images/scheme_light.svg">
</picture>

### Architectural Restrictions and Other Limitations of the Old Version

| #  | Limitation                                                                                                                                                                                                                                                                                                                                   | How It’s Solved in the New Version                                                                                                                                                                                                                                                         |
|:--:|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| 1  | Windows support only                                                                                                                                                                                                                                                                                                                         | Windows-x64, Linux-x64, macOS-x64, macOS-arm64 support by .NET                                                                                                                                                                                                                             |
| 2  | Single-threaded architecture limiting throughput                                                                                                                                                                                                                                                                                             | Based on the Java API, each subscription object ([DXFeedSubscription](https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXFeedSubscription.html)) *can* run on its own thread                                                                                                              |
| 3  | User code in event callbacks (for example, [OnQuote](https://docs.dxfeed.com/net-api/classcom_1_1dxfeed_1_1api_1_1extras_1_1EventPrinter.html#a39bcd590edd9524b64b5fee00d56fccf)) is executed in the socket read thread, which can significantly reduce throughput                                                                           | Socket processing threads and callback threads are separated                                                                                                                                                                                                                               |
| 4  | In event callbacks, one market event type and one data portion always arrive (excluding snapshot subscription), which increases the load on the CPU with a large amount of incoming data                                                                                                                                                     | Event callbacks can receive different market event types, and more than one by batch                                                                                                                                                                                                       |
| 5  | It’s impossible to subscribe to data without getting [regionals](https://kb.dxfeed.com/en/data-model/exchange-codes.html) (if it is available for the market event) or only for a certain regional                                                                                                                                           | ```subscription.AddSymbols("AAPL");``` - [composite](https://kb.dxfeed.com/en/data-model/qd-model-of-market-events.html#quote-47603)<br>```subscription.AddSymbols("AAPL&Q");``` - [regional](https://kb.dxfeed.com/en/data-model/qd-model-of-market-events.html#quote-x--regional-quote-) |
| 6  | It’s impossible to subscribe to Order event (excluding snapshot subscription) without getting: all [sources](https://kb.dxfeed.com/en/data-model/qd-model-of-market-events.html#order-x), Order by Quote (including regionals), Order by [MarketMaker](https://kb.dxfeed.com/en/data-model/qd-model-of-market-events.html#marketmaker-47603) | ```subscription.AddSymbols(new IndexedEventSubscriptionSymbol("AAPL", OrderSource.NTV));``` - [Order.Source]() determines which data is being subscribed to                                                                                                                                |
| 7  | Data is mixed up when creating two subscriptions (regular and time series) for the same market event type. Both regular and time series data go to both subscriptions                                                                                                                                                                        | Each subscription instance receives only the data requested                                                                                                                                                                                                                                |
| 8  | Each subsequent request for the same symbol set in a subscription instance overwrites the existing one in another subscription instance                                                                                                                                                                                                      | Subscription instances and the data they receive are independent of each other                                                                                                                                                                                                             |
| 9  | Removing a symbol from one subscription instance caused it to be removed from all others                                                                                                                                                                                                                                                     | Subscription instances and the data they receive are independent of each other                                                                                                                                                                                                             |
| 10 | Incorrect behavior when reading from a file (if a market event in the file hasn’t been subscribed to). Reading from a file always occurs at maximum speed. The supported format is binary only                                                                                                                                               | ```endpoint.Connect(@"file:tape.txt[format=text]");``` - processing a text file with at it's "real" speed by timestamps<br>```endpoint.Connect(@"file:tape.bin[format=binary,speed=max]");``` - processing a binary file with max speed                                                    |

## Documentation

Find useful information in our self-service dxFeed Knowledge Base or .NET API documentation:

- [dxFeed Graal .NET API documentation](https://dxfeed.github.io/dxfeed-graal-net-api/)
- [dxFeed Knowledge Base](https://kb.dxfeed.com/index.html?lang=en)
    * [Getting Started](https://kb.dxfeed.com/en/getting-started.html)
    * [Troubleshooting](https://kb.dxfeed.com/en/troubleshooting-guidelines.html)
    * [Market Events](https://kb.dxfeed.com/en/data-model/dxfeed-api-market-events.html)
    * [Event Delivery contracts](https://kb.dxfeed.com/en/data-model/model-of-event-publishing.html#event-delivery-contracts)
    * [dxFeed API Event classes](https://kb.dxfeed.com/en/data-model/model-of-event-publishing.html#dxfeed-api-event-classes)
    * [Exchange Codes](https://kb.dxfeed.com/en/data-model/exchange-codes.html)
    * [Order Sources](https://kb.dxfeed.com/en/data-model/qd-model-of-market-events.html#order-x)
    * [Order Book reconstruction](https://kb.dxfeed.com/en/data-model/dxfeed-order-book/order-book-reconstruction.html)
    * [Symbology Guide](https://kb.dxfeed.com/en/data-model/symbology-guide.html)

## Requirements

### Windows

Only x64 versions are supported.

| OS                                    | Version        | Architectures |
|---------------------------------------|----------------|---------------|
| [Windows][Windows-client]             | 8, 8.1         | x64           |
| [Windows 10][Windows-client]          | Version 1607+  | x64           |
| [Windows 11][Windows-client]          | Version 22000+ | x64           |
| [Windows Server][Windows-Server]      | 2012+          | x64           |
| [Windows Server Core][Windows-Server] | 2012+          | x64           |
| [Nano Server][Nano-Server]            | Version 1809+  | x64           |

#### Requirements

* .NET compatible with .NET Standard 2.0 (not required for self-contained assemblies)
* [Visual C++ Redistributable for Visual Studio 2015][vc_redist]

[Windows-client]: https://www.microsoft.com/windows/

[Windows-Server]: https://learn.microsoft.com/windows-server/

[Nano-Server]: https://learn.microsoft.com/windows-server/get-started/getting-started-with-nano-server

[vc_redist]: https://aka.ms/vs/17/release/vc_redist.x64.exe

### Linux

Only x64 versions are supported.

#### Requirements

* .NET compatible with .NET Standard 2.0 (not required for self-contained assemblies)

#### Libc compatibility

- [glibc][glibc]: 2.17+ (from Oracle Linux 7)
- [musl][musl]: gcompat (glibc compatibility layer) for musl is required. Installation on alpine
  linux `apk update && apk add gcompat libstdc++`

#### Libpthread compatibility

A symlink on libpthread.so, libpthread.so.0, or libcoreclr.so must exist.

[glibc]: https://www.gnu.org/software/libc/

[musl]: https://musl.libc.org/

### macOS

| OS             | Version | Architectures |
|----------------|---------|---------------|
| [macOS][macOS] | 14+     | Arm64         |

Intel Macs and x64 processes under Rosetta 2 are not supported since v4.0.0: the Graal Native SDK 4.0.0 has no library
for macOS x64. An application for them stays on v3.4.0; on Apple silicon use the Arm64 version of .NET.

[macOS]: https://support.apple.com/macos

#### Requirements

* .NET compatible with .NET Standard 2.0 (not required for self-contained assemblies)

These are the requirements of the library. The self-contained tools from the release have their own, see [Tools](#tools).

## Installation

Add the `DxFeed.Graal.Net` package to your project using the NuGet package manager.

#### Using Visual Studio:

1. Open your solution in Visual Studio.
2. Right-click on the project in `Solution Explorer` and select `Manage NuGet Packages`.
3. Switch to the `Browse` tab, select the dxFeed source, and search for `DxFeed.Graal.Net`.
4. Click `Install` to add the package to your project.

#### Using JetBrains Rider:

1. Open your solution in JetBrains Rider.
2. Right-click on the project in the `Solution` and select `Manage NuGet Packages`.
3. Switch to the `Packages` tab, select the dxFeed source, and search for `DxFeed.Graal.Net`.
4. Right-click on the package and select `Install` to add the package to your project.

> If you are using .NET Framework and building for platform target `AnyCPU`, be sure to uncheck `Prefer 32-bit` in
> `Properties->Build `for the project. We only support 64-bit builds.

#### Using VSCode:

1. Create a new project: `dotnet new console --framework net10.0 --use-program-main`
2. Add the DxFeed.Graal.Net package to your project: `dotnet add package DxFeed.Graal.Net`
3. Copy and paste the following code into the `Program.cs` file:

```csharp
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

namespace sandbox;

internal abstract class Program
{
    public static async Task Main(string[] args)
    {
        var address = "demo.dxfeed.com:7300";
        var symbol = "AAPL";
        var sub = DXEndpoint.GetInstance().Connect(address).GetFeed().CreateSubscription(typeof(Quote));
        sub.AddEventListener(events =>
        {
            foreach (var quote in events)
            {
                Console.WriteLine(quote);
            }
        });
        sub.AddSymbols(symbol);
        await Task.Delay(Timeout.Infinite);
    }
}
```

4. Run project: `dotnet run`
5. Add C# support to VSCode by following the instructions [here](https://code.visualstudio.com/docs/languages/dotnet)
6. You can now open this directory in VSCode

### Native library build variants

`DxFeed.Graal.Net` depends on [DxFeed.Graal.Native](https://www.nuget.org/packages/DxFeed.Graal.Native/), the native
library built with GraalVM Community Edition, and needs nothing else. Two optional packages of the same version replace
it with a library built with Oracle GraalVM at `-O3`:
[DxFeed.Graal.Native.Oracle](https://www.nuget.org/packages/DxFeed.Graal.Native.Oracle/) and
[DxFeed.Graal.Native.Oracle.G1](https://www.nuget.org/packages/DxFeed.Graal.Native.Oracle.G1/) (the G1 GC). Their pages
on nuget.org show how to use them with `DxFeed.Graal.Net`.

With `DxFeed.Graal.Native.Oracle.G1`, a wrong value of a heap or GC option passed with
[IsolateArguments](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.IsolateArguments.html)
(`-Xmx64q`, also `-Xms`, `-Xmn`, `-XX:MaxHeapSize`, `-XX:ParallelGCThreads` and the other options listed there), or a
maximum heap larger than the address space, does not throw: the runtime prints one line to stderr and ends the process
with the exit code 1. Check these values before the first call to the API. The other packages throw a
`GraalException` for such a value.

## Usage

### How to connect to QD endpoint

```csharp
using System;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

// For token-based authorization, use the following address format:
// "demo.dxfeed.com:7300[login=entitle:token]"
using var endpoint = DXEndpoint.Create().Connect("demo.dxfeed.com:7300");
using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
subscription.AddEventListener(events =>
{
    foreach (var e in events)
    {
        Console.WriteLine(e);
    }
});
subscription.AddSymbols("AAPL");
Console.ReadKey();
```

<details>
<summary>Output</summary>
<br>

```
I 231130 141419.914 [main] QD - Using QDS-3.325+file-UNKNOWN, (C) Devexperts
I 231130 141419.925 [main] QD - Using scheme com.dxfeed.api.impl.DXFeedScheme slfwemJduh1J7ibvy9oo8DABTNhNALFQfw0KmE40CMI
I 231130 141419.934 [main] MARS - Started time synchronization tracker using multicast 239.192.51.45:5145 with SFmog
I 231130 141419.937 [main] MARS - Started JVM self-monitoring
I 231130 141419.938 [main] QD - qdnet with collectors [Ticker, Stream, History]
I 231130 141419.950 [main] ClientSocket-Distributor - Starting ClientSocketConnector to demo.dxfeed.com:7300
I 231130 141419.950 [demo.dxfeed.com:7300-Reader] ClientSocketConnector - Resolving IPs for demo.dxfeed.com
I 231130 141419.951 [demo.dxfeed.com:7300-Reader] ClientSocketConnector - Connecting to 208.93.103.170:7300
I 231130 141420.099 [demo.dxfeed.com:7300-Reader] ClientSocketConnector - Connected to 208.93.103.170:7300
D 231130 141420.246 [demo.dxfeed.com:7300-Reader] QD - Distributor received protocol descriptor multiplexor@fFLro [type=qtp, version=QDS-3.319, opt=hs, mars.root=mdd.demo-amazon.multiplexor-demo1] sending [TICKER, STREAM, HISTORY, DATA] from 208.93.103.170
Quote{AAPL, eventTime=0, time=20231130-135604.000+03:00, timeNanoPart=0, sequence=0, bidTime=20231130-135548+03:00, bidExchange=Q, bidPrice=189.43, bidSize=3, askTime=20231130-135604+03:00, askExchange=Q, askPrice=189.49, askSize=1}
```

</details>

### How to connect to dxLink

```csharp
using System;
using DxFeed.Graal.Net;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Events.Market;

// Enable experimental feature.
SystemProperty.SetProperty("dxfeed.experimental.dxlink.enable", "true");
// Set scheme for dxLink.
SystemProperty.SetProperty("scheme", "ext:opt:sysprops,opt:dxprops,resource:dxlink.xml");

// For token-based authorization, use the following address format:
// "dxlink:wss://demo.dxfeed.com/dxlink-ws[login=dxlink:token]"
using var endpoint = DXEndpoint.Create().Connect("dxlink:wss://demo.dxfeed.com/dxlink-ws");
using var subscription = endpoint.GetFeed().CreateSubscription(typeof(Quote));
subscription.AddEventListener(events =>
{
    foreach (var e in events)
    {
        Console.WriteLine(e);
    }
});
subscription.AddSymbols("AAPL");
Console.ReadKey();
```

<details>
<summary>Output</summary>
<br>

```
I 231130 141308.314 [main] QD - Using QDS-3.325+file-UNKNOWN, (C) Devexperts
I 231130 141308.326 [main] QD - Using scheme com.dxfeed.api.impl.DXFeedScheme slfwemJduh1J7ibvy9oo8DABTNhNALFQfw0KmE40CMI
I 231130 141308.351 [main] MARS - Started time synchronization tracker using multicast 239.192.51.45:5145 with DgKtZ
I 231130 141308.358 [main] MARS - Started JVM self-monitoring
I 231130 141308.359 [main] QD - qdnet with collectors [Ticker, Stream, History]
I 231130 141308.384 [main] DxLinkClientWebSocket-Distributor - Starting DxLinkClientWebSocketConnector to wss://demo.dxfeed.com/dxlink-ws
SLF4J: Failed to load class "org.slf4j.impl.StaticLoggerBinder".
SLF4J: Defaulting to no-operation (NOP) logger implementation
SLF4J: See http://www.slf4j.org/codes.html#StaticLoggerBinder for further details.
I 231130 141308.392 [wss://demo.dxfeed.com/dxlink-ws-Writer] DxLinkClientWebSocket-Distributor - Connecting to wss://demo.dxfeed.com/dxlink-ws
I 231130 141308.938 [wss://demo.dxfeed.com/dxlink-ws-Writer] DxLinkClientWebSocket-Distributor - Connected to wss://demo.dxfeed.com/dxlink-ws
D 231130 141310.105 [oioEventLoopGroup-2-1] QD - Distributor received protocol descriptor [type=dxlink, version=0.1-0.18-20231017-133150, keepaliveTimeout=120, acceptKeepaliveTimeout=5] sending [] from wss://demo.dxfeed.com/dxlink-ws
D 231130 141310.106 [oioEventLoopGroup-2-1] QD - Distributor received protocol descriptor [type=dxlink, version=0.1-0.18-20231017-133150, keepaliveTimeout=120, acceptKeepaliveTimeout=5, authentication=] sending [] from wss://demo.dxfeed.com/dxlink-ws
Quote{AAPL, eventTime=0, time=20231130-135604.000+03:00, timeNanoPart=0, sequence=0, bidTime=20231130-135548+03:00, bidExchange=Q, bidPrice=189.43, bidSize=3, askTime=20231130-135604+03:00, askExchange=Q, askPrice=189.49, askSize=1}
```

</details>

To familiarize with the dxLink protocol, please click [here](https://demo.dxfeed.com/dxlink-ws/debug/#/protocol).

### Authentication

An endpoint logs in to a server that requires it in one of these ways:

- with the fixed credentials of a user: `DXEndpoint.User()` and `DXEndpoint.Password()` before `Connect()`;
- with a token in the address: `demo.dxfeed.com:7300[login=entitle:<token>]` for a QD endpoint,
  `dxlink:wss://demo.dxfeed.com/dxlink-ws[login=dxlink:<token>]` for dxLink; a new token needs a new `Connect()` with
  the new address;
- with a [LoginHandler](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Auth.LoginHandler.html)
  (experimental), which gives the connection a token whenever the server asks for one and renews the token without a
  new address. The address selects the handler with `login=callback:<name>`; `LoginHandler.Address()` adds it.

```csharp
using System.Threading;
using DxFeed.Graal.Net.Api;
using DxFeed.Graal.Net.Auth;

// FetchTokenAsync stands for the token service of the application, such as an HTTP request to an identity provider.
// The provider runs on the thread pool, once per login request of the server.
using var handler = new LoginHandler(
    async (string reason, CancellationToken cancellation) => await FetchTokenAsync(cancellation));
// The endpoint is declared after the handler, so it is closed before the handler is disposed.
using var endpoint = DXEndpoint.Create().Connect(handler.Address("demo.dxfeed.com:7300"));

// Before the token expires: later connections send the new token, and Reconnect() switches the live one at once.
handler.SetToken(await FetchTokenAsync(CancellationToken.None));
endpoint.Reconnect();
```

- The handler can be a callback instead, `new LoginHandler((LoginRequest request, string reason) => ...)`, which
  answers each request with `request.Complete(token)` or `request.Fail(message)`, during the call or later from any
  thread. It runs on the thread that reads the connection, so it must not block. Give the parameters of the lambda
  their types: a lambda with untyped parameters whose body only throws binds to the provider overload.
- The reason is the text of the server: `LOGIN Required` at the first login and `Access denied` after a rejected token
  for a QD endpoint, `UNAUTHORIZED` in both cases for dxLink. Answer a dxLink request with a token only when it is
  known to be valid: a rejected token sent again is rejected again.
- A failed or unanswered request leaves the connection without data until the server closes it (after its
  authentication timeout, 5 minutes by default). To try again sooner, call `SetToken()`, then `Reconnect()`.
- A connection that starts while the handler has no current token, and gets the login request of a QD server only
  after another connection of the handler has received a token, sends no token and does not call the handler: it gets
  no data until the server closes it after its authentication timeout. This happens when several endpoints of one
  handler connect at the same time; give the handler an initial token, or connect the other endpoints after the first
  one has logged in.
- An exception of the callback or the provider fails the request. The failure message and the line of the log
  (`Console.Error` by default, see [Logging](#logging)) name the type of the exception, never its message, which may
  hold a token.
- Dispose the handler after the endpoints that use it are closed or connected to an address that does not select it.
- A `dxlink:` address needs the properties shown in [How to connect to dxLink](#how-to-connect-to-dxlink).
- The login handlers need the Graal Native SDK 4.0.0 or later; with an older native library the constructor throws
  `NotSupportedException`.

Since the Graal Native SDK 3.20.0, an address with `[login=callback:<name>]` always selects the login handler with that
name: it no longer means the basic login of a user named `callback`. Give such a user with `DXEndpoint.User()` and
`DXEndpoint.Password()`.

`LoginHandler` and `LoginRequest` are experimental: they may change in a future version, and the compiler reports
their use as the error `DXFEED0001`. To opt in, suppress the diagnostic in the project file:

```xml
<PropertyGroup>
  <NoWarn>$(NoWarn);DXFEED0001</NoWarn>
</PropertyGroup>
```

or in the code with `#pragma warning disable DXFEED0001`. The ready signal of `EventQueue` (`SetReadySignal`,
`ClearReadySignal`) is experimental in the same way.
See [LoginHandlerSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/LoginHandlerSample).

### Slow consumers

When the listeners of a subscription are slower than the feed, the native library drops the events that overflow its
buffer. The lasting events (such as `Quote`) are conflated to the last event of each symbol instead. Compare
`DXFeedSubscription.TotalDroppedEvents` with its earlier value to detect a loss: the number never decreases.
After a loss of indexed or time series events (such as `Order` or `Candle`), subscribe to the symbols again to get
a new snapshot. A thread that polls an `EventQueue` compares `EventQueue.DroppedEvents` after each poll instead: if
it grew, events were lost before the ones that the poll returned.

```csharp
long dropped = 0;
var timer = new Timer(_ =>
{
    var total = subscription.TotalDroppedEvents;
    if (total > dropped)
    {
        Console.WriteLine($"Lost {total - dropped} events");
        dropped = total;
    }
}, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
```

To lower the rate of the data, `DXEndpoint.SetRequestedAggregationPeriod` (or the property
`dxfeed.requestedAggregationPeriod`) asks the server to aggregate the data on its side, which also reduces the traffic;
`DXFeedSubscription.AggregationPeriod` aggregates on the client only. `GetAggregationPeriodInfo()` of the endpoint and
of the subscription tells the periods that were applied.

### Logging

By default the native library writes its log to the console (or to the files of the system properties `log.file` and
`err.file`) at the level of the system property `log.level` (`INFO` by default), and the library writes its own
failures that it cannot throw, such as an exception of a listener, to `Console.Error`.
[Logging](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Logging.html) brings both to one
.NET callback and changes the level at run time:

```csharp
using DxFeed.Graal.Net;

// Once per process, before the first use of the API; from then on nothing is written to the console or the log files.
Logging.SetListener(entry => Console.WriteLine(entry));
// At any time.
Logging.SetLevel(LoggingLevel.Warn);
```

- A [LogEntry](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.LogEntry.html) has the level,
  the time (UTC), the thread, the logger name (`DxFeed.Graal.Net` for the messages of the library itself), the message,
  and the class name and the stack frames of the exception. It never has the message of an exception, which may quote
  a token or a password, and the texts of the native library pass the credential masker of the library: the user
  information of an address and the values of keys such as `login`, `password` or `token` become `****`.
- The listener cannot be removed or replaced: a second `SetListener` throws `InvalidOperationException`.
- The listener runs on the thread that logs and may run on several threads at once: it must be thread-safe and
  should return quickly. A message that the listener itself logs is dropped; its exception is written to `Console.Error` by
  its type and does not stop the log.
- To pass the entries to `Microsoft.Extensions.Logging`, map the level and write the entry to an `ILogger`:

  ```csharp
  var logger = loggerFactory.CreateLogger("DxFeed");
  Logging.SetListener(entry => logger.Log(
      entry.Level switch
      {
          LoggingLevel.Trace => LogLevel.Trace,
          LoggingLevel.Debug => LogLevel.Debug,
          LoggingLevel.Info => LogLevel.Information,
          LoggingLevel.Warn => LogLevel.Warning,
          _ => LogLevel.Error,
      },
      "[{Thread}] {Logger} - {Message}{Exception}",
      entry.ThreadName,
      entry.LoggerName,
      entry.Message,
      entry.ExceptionClassName == null ? string.Empty : $"\n{entry.ExceptionClassName}\n{entry.ExceptionStackTrace}"));
  ```

- `Logging.SetErrLevel` sets the level of the `err.file` of the native library when no listener is set.

See [LoggingSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/LoggingSample).

### Shutdown

At the end of the application, shut the native library down before the objects that its listeners use are gone:

```csharp
using DxFeed.Graal.Net;

// Stops the calls of all the listeners, closes all the endpoints (the default ones too), event queues and instrument
// profile connections, and waits for the endpoints. False if the timeout expires first.
if (!SdkShutdown.Shutdown(TimeSpan.FromSeconds(30)))
{
    Console.Error.WriteLine("The shutdown of the native library did not complete in time");
}

// Then dispose the remaining endpoints, subscriptions, models and event queues as usual, and exit.
```

- After `Shutdown()` returns, no listener is called and no call of a listener is in progress, and every poll of an
  `EventQueue` returns `null` at once, so the polling threads end.
- The shutdown cannot be undone: listeners added afterwards are never called, event queues created afterwards are
  closed from the start, endpoints created afterwards are not closed by it. A second call closes what was created since
  the first one.
- Call it from a thread of the application: a call from a listener or another callback of the native library throws
  `InvalidOperationException` where the library can detect it, and may wait forever where it cannot (a listener of an
  endpoint with an `InPlaceExecutor` runs on a thread of the application). Do not hold a lock that a listener may take,
  and do not call it from a handler of `AppDomain.ProcessExit`.
- When the timeout expires, the shutdown keeps running on its own thread: a listener may still be in a call, so keep the
  state it uses; the process may exit.
- At the start of the shutdown the tasks of `DXFeed` requests that are not complete fail with a `JavaException`; so do
  the requests made after the shutdown, unless their result is available at once.
- `SdkShutdown.CloseAllAndAwaitTermination()` closes all the endpoints and connections and waits for them without
  stopping the listeners.

#### Application domains of .NET Framework

An application domain that uses the API can be unloaded while the process lives on, as IIS and test runners do. Each
domain has its own instance of the native library state, with its own endpoints, listeners and logging listener, so the
domains do not affect each other, and a new domain can use the API after another one is unloaded.

- When a domain other than the default one is unloaded, the library calls `SdkShutdown.Shutdown()` for that domain: its
  listeners stop and its endpoints and connections are closed. Nothing calls into the unloaded domain.
- The unload waits for the listener calls in progress and for the endpoints without a limit. Do not unload a domain from
  a listener, and do not block in a listener. To bound the wait, call `SdkShutdown.Shutdown(timeout)` first and unload
  the domain only if it returns `true`.
- The memory of that state is not freed until the process exits, so an application that unloads domains often grows.
- `DxFeed.Graal.Native.Oracle.G1` allows one domain per process: it ends the process when a second one starts to use
  the API.

## Tools

[Tools](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/)
is a collection of utilities that allow you to subscribe to various market events for the specified symbols. The tools
can be downloaded from [Release](https://github.com/dxFeed/dxfeed-graal-net-api/releases)
(including self-contained versions, that do not require .NET installation).
The self-contained tools are .NET 10 applications, so they run only on the OS versions that
[.NET 10 supports](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md), which may be newer than
the [requirements](#requirements) of the library (on macOS, for example).

The tools:

* [Diagnose](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/Diagnose/DiagnoseTool.cs)
  checks the way to the data of an address step by step (DNS, TCP, the endpoint, the events) and prints a verdict with a
  hint: the first step when there is no data; see [Diagnose](#diagnose) below
* [Connect](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/Connect/ConnectTool.cs)
  connects to the specified address(es) and subscribes to the specified events with the specified symbol
* [Dump](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/Dump/DumpTool.cs)
  dumps all events received from address. This was designed to retrieve data from a file
* [PerfTest](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/PerfTest/PerfTestTool.cs)
  connects to the specified address(es) and calculates performance counters (events per second, memory usage, CPU usage,
  the used heap and the GC counts and times of the Graal isolate, etc.); a value the GC does not give (with a native
  package built with the G1 GC) is shown as `n/a`
* [LatencyTest](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/LatencyTest/LatencyTestTool.cs)
  connects to the specified address(es) and calculates latency
* [Qds](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/Qds/QdsTool.cs)
  collection of tools ported from the Java qds-tools. `connect` with a tape (`-t <file>`) and the stream or history
  contract (`-c stream`, `-c history`) drops the oldest records not yet written when the tape falls behind the incoming
  data, and goes on: the drops show only in the log, as "records skipped" lines and a non-zero `Dropped:` in the
  statistics of `-s`. A text tape falls behind at a much lower feed rate than with the Java qds-tools. To record a fast
  feed, use a binary tape or the Java qds-tools, and check the log for skipped records
* [NetTest](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/src/DxFeed.Graal.Net.Tools/NetTest/NetTestTool.cs)
  publishes generated events (`p`) or receives them and measures the end-to-end lag (`c`), by the NetTest specification
  of the Graal Native SDK; see [NetTest](#nettest) below

To run tools on macOS, it may be necessary to unquarantine them:

```
sudo /usr/bin/xattr -r -d com.apple.quarantine <directory_with_tools>
```

### Diagnose

When there is no data, start with `Tools Diagnose`: it checks the way to the data of an address step by step and prints
a verdict, as the Diagnose tools of the C++, Go and Rust APIs do.

```shell
Tools Diagnose demo.dxfeed.com:7300 Quote,Trade AAPL,IBM --report diagnose.txt
```

It prints the versions (API, Graal Native SDK, QD, platform), resolves each host of the address to its IP addresses
and tries a TCP connect to each, connects an endpoint and prints its states and connection errors, subscribes for 10
seconds (`--duration <seconds>`, from 1 to 3600) and prints the first events of each type, their flags, the number of
events per type, the time of the last event per symbol and the receive time minus the event time. The verdict:

- `DATA`: the events came for all types and symbols; `PARTIAL DATA`: for some of them (the others are listed);
- `CONNECTED, NO DATA`: connected, but no events: likely not entitled or not in the endpoint filter; check the endpoint
  IPF (a symbol that does not trade now is silent too);
- `CANNOT CONNECT`: with the last connection error; `CANNOT RESOLVE`: the host name does not resolve.

`--compare <address2>` runs the same check for a second address and compares the two. `--report <file>` writes the
output to a file that can be attached to a question to the support. `-p <key=value,...>` sets the properties of the
endpoint. The exit code is 0 for `DATA`, 2 for `PARTIAL DATA`, 3 for `CONNECTED, NO DATA`, 4 for `CANNOT CONNECT`, 5 for
`CANNOT RESOLVE` (with `--compare`, the worse of the two) and 1 for a wrong argument or an error.

Logins, user names, passwords and tokens are hidden (`***`) in the output, the report and the messages: the values of
`login`, `user`, `auth`, the keys that end with `password`, `token`, `secret` and the like, `user:password@` before a
host, and the credentials of the addresses and the properties wherever they occur. An error is named by its type (a
socket error code, the Java class of a connection error), never by the message of an exception. The log of the native
library goes to stderr as before and is not a part of the report.

### NetTest

`Tools NetTest` is the .NET API tool of the NetTest specification `nettest/1` of the Graal Native SDK 3.20.0
([nettest.md](https://github.com/dxFeed/dxfeed-graal-native-sdk/blob/v3.20.0/docs/wrapper-guide/nettest.md)): the
command line, the output lines, the summary file, the `/metrics` endpoint and the exit codes are those of the NetTest of
the other dxFeed APIs, so one stand runs and compares them. `Tools NetTest --help` (or `-h`, `-help`) prints the
options. For example, a producer at 500,000 events per second and a consumer of the stream contract with the summary of
each side:

```shell
Tools NetTest p :7001 -S 100000 -c stream -r */500k --duration 5m --summary producer.json
Tools NetTest c 127.0.0.1:7001 -S 100000 -c stream --warmup 30s --duration 5m --summary consumer.json
```

The tool has three of the four optional features of the specification:

- `quote`: `--event Quote` next to `Trade` (the default) and `TimeAndSale`. The consumer measures the lag of a quote from
  the later of its bid and ask times and the millisecond packed with its sequence.
- `delivery`: `c --delivery poll` takes the events of each instance from an `EventQueue` on a thread of the tool
  instead of a listener on a thread of the native library.
- `isolate`: the `-Xmx<size>`, `-Xms<size>`, `-Xmn<size>`, `-Xss<size>` and `-XX:<option>` options go to the Graal
  isolate when it is created (`IsolateArguments.Set`). Other `-X` arguments are command line errors. An option the
  isolate rejects ends the tool with exit code 2 and the line `NetTest: the isolate rejected one of the options: <the
  options>`; the tool checks the sizes itself first, since the native package built with the G1 garbage collector ends
  the process on a wrong size.

It has no `legacy` (`p --legacy`): the Graal Native SDK 4.0.0 removed the deprecated publishing function that it used.

`--metrics-port [<host>:]<port>` serves the metrics of the run at `/metrics` for Prometheus (on `127.0.0.1` without a
host); port 0 takes a free port, printed in the `{*NetTestMetrics-<name>*}` line. Ctrl+C (SIGINT) and SIGTERM end the run like
`--duration`, with the last block, the summary and exit code 0; a second signal ends the process at once.

Credentials in the address (the token of `login=`, `password=`, the password of `auth=` and of `user:password@`) and
in the `-D` properties named like a password or a token are shown as `***` in the summary file and in the `NetTest:`
messages; the log of the native library on stderr is not filtered and may still name the login token.

#### Differences from the specification

- A generator stuck in a publishing call (with `STREAM_PUBLISHER` on a full buffer) is not interrupted: .NET cannot
  interrupt a thread in native code. After 5 s the tool warns, skips the wait for the processed events and closes the
  endpoints without it.
- `reuse_effective` of the producer summary is always `false`: the API copies the published events into the isolate,
  so `--reuse` reuses only the .NET objects.
- The consumer takes the receive time after the .NET API has converted the received list of events, so the lag
  includes that conversion.
- The time comes from `DateTime.UtcNow`, which counts in 100 ns ticks, so the nanosecond part of the published events is
  a multiple of 100.
- The runtime line and the runtime metrics describe the Graal isolate (its heap and garbage collections), not the .NET
  runtime.
- The isolate is not torn down at the end of the run, so the options of the isolate that print at its tear-down, such
  as `-XX:+PrintGCSummary`, print nothing.

## Samples

### API

- [x] [AuthSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/AuthSample)
  demonstrates how to connect to an endpoint that requires an authentication token,
  subscribe to market data events, and handle periodic token updates
- [x] [ConnectSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/ConnectSample)
  demonstrates how to connect to the endpoint and subscribe to various market events
- [x] [LoginHandlerSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/LoginHandlerSample)
  demonstrates how a login handler gives a connection an auth token whenever the server asks for one and renews
  the token without a restart (experimental API)
- [x] [LoggingSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/LoggingSample)
  demonstrates how to receive the log of the library in a .NET callback and change its level at run time
- [x] [OnDemandSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/OnDemandSample)
  demonstrates how to replay the tick-by-tick history of market data with `OnDemandService`
- [x] [PrintQuoteEventsSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/PrintQuoteEventsSample)
  demonstrates how to subscribe to the `Quote` event, using a `DxFeed` instance singleton
  and `dxfeed.system.properties` file
- [x] [PublishProfilesSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/PublishProfilesSample)
  demonstrates how to publish the `Profile` events of the symbols that clients subscribe to, using
  `DXPublisher.GetSubscription`
- [x] [QuoteAndTradeSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/QuoteAndTradeSample)
  demonstrates how to create multiple event listeners and subscribe to `Quote` and `Trade` events
- [x] [ReconnectSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/ReconnectSample)
  demonstrates how to connect to an endpoint, subscribe to market data events, handle reconnections
  and re-subscribing
- [x] [RequestProfileSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/API/RequestProfileSample)
  demonstrates how to request the last `Profile` of a symbol with `GetLastEventAsync`

### Candle

- [x] [CandleSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Candle/CandleSample)
  demonstrates how to subscribe to `Candle` events
- [x] [CandleDataSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Candle/CandleDataSample)
  demonstrates how to download `Candle` and `TimeAndSale` events from the candle web service with `HistoryEndpoint`
- [x] [FetchDailyCandlesSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Candle/FetchDailyCandlesSample)
  demonstrates how to fetch last N-days of candles for a specified symbol

### Console

- [x] [LastEventConsoleSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Console/LastEventConsoleSample)
  demonstrates how to subscribe to various market events with the dxFeed API, cache them in memory, and
  take snapshots of these events based on user input

### File

- [x] [ConvertTapeFileSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/File/ConvertTapeFileSample)
  demonstrates how to convert one tape file to another tape file with optional intermediate processing or filtering
- [x] [FileParserSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/File/FileParserSample)
  demonstrates how to read events from a tape file
- [x] [TapeWriterSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/File/TapeWriterSample)
  demonstrates how to write QD records to a tape file with the tape writer of the native SDK, without an endpoint
- [x] [WriteTapeFileSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/File/WriteTapeFileSample)
  demonstrates how to write events to a tape file

### IPF

- [x] [IpfSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/IPF/IpfSample)
  demonstrates how to get Instrument Profiles
- [x] [IpfLiveSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/IPF/IpfLiveSample)
  demonstrates how to get live updates for Instrument Profiles
- [x] [IpfWriteSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/IPF/IpfWriteSample)
  demonstrates how to write Instrument Profiles to a file and to a stream, and how to read them back
- [x] [OptionChainSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/IPF/OptionChainSample)
  demonstrates how to build option chains, and prints quotes for nearby option strikes

### Model

- [x] [IncOrderSnapshotSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Model/IncOrderSnapshotSample)
  demonstrates how to subscribe to the Order event and handle snapshots and updates
- [x] [MultipleMarketDepthSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Model/MultipleMarketDepthSample)
  demonstrates how to use the `MarketDepthModel` to manage and display order books for multiple symbols
- [x] [OrderBookModelSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Model/OrderBookModelSample)
  demonstrates how to use the `OrderBookModel` to build the order book of a symbol with a filter and a lot size
- [x] [EventModelSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Model/EventModelSample)
  demonstrates how to keep the daily candles and the orders of a symbol in the list models `TimeSeriesEventModel`
  and `IndexedEventModel`
- [x] [SimpleOrderBookSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Model/SimpleOrderBookSample)
  demonstrates how to build an order book of a symbol and an order source from the `Order` events of
  `IndexedTxModel` and print its top levels with the scope of each order

### Schedule

- [x] [ScheduleSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/Schedule/ScheduleSample)
  demonstrates how to get various scheduling information for instruments

### UI

- [x] [MarketDepthModelSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/UI/MarketDepthModelSample)
  demonstrates how to draw a Market Depth using Avalonia UI
- [x] [CandleChartSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/UI/CandleChartSample)
  demonstrates how to draw a Candlestick Chart using Avalonia UI
- [x] [PriceLevelBookSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/UI/PriceLevelBookSample)
  demonstrates how to compile a price level book (market by price) that aggregates individual orders
  (market by order)
- [x] [TimeAndSalesSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/UI/TimeAndSalesSample)
  demonstrates how to show the last trades of a symbol (`TimeAndSale` events with `IndexedTxModel`) and the
  description of the instrument from its `Profile` using Avalonia UI

### ORCS API (PriceLevelService)
- [x] [PriceLevelServiceClientSample](https://github.com/dxFeed/dxfeed-graal-net-api/tree/main/samples/PriceLevelService/PriceLevelServiceClientSample)
  shows how to use ORCS API by PriceLevelService.

## Current State

### Endpoint Roles

- [x] [FEED](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXEndpoint.Role.html#fields)
  connects to the remote data feed provider and is optimized for real-time or delayed data processing,
  this is a default role

- [x] [STREAM_FEED](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXEndpoint.Role.html#fields)
  is similar to `Feed` and also connects to the remote data feed provider but is designed for bulk data parsing from
  files
  ([DxFeedFileParser](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/samples/File/FileParserSample/Program.cs))

- [x] [PUBLISHER](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXEndpoint.Role.html#fields)
  connects to the remote publisher hub (also known as multiplexor) or creates a publisher on the local host
  ([WriteTapeFile](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/samples/File/WriteTapeFileSample/Program.cs))

- [x] [STREAM_PUBLISHER](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXEndpoint.Role.html#fields)
  is similar to `Publisher` and also connects to the remote publisher hub, but is designed for bulk data publishing
  ([ConvertTapeFile](https://github.com/dxFeed/dxfeed-graal-net-api/blob/main/samples/File/ConvertTapeFileSample/Program.cs))

- [x] [LOCAL_HUB](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXEndpoint.Role.html#fields)
  is a local hub without the ability to establish network connections. Events published via `Publisher` are delivered to
  local `Feed` only

### Event Types

- [x] [Order](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.Order.html)
  is a snapshot of the full available market depth for a symbol

- [x] [SpreadOrder](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.SpreadOrder.html)
  is a snapshot of the full available market depth for all spreads

- [x] [AnalyticOrder](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.AnalyticOrder.html)
  is an `Order` extension that introduces analytic information, such as adding iceberg-related information to a given
  order

- [x] [Trade](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.Trade.html)
  is a snapshot of the price and size of the last trade during regular trading hours and an overall day volume and day
  turnover

- [x] [TradeETH](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.TradeETH.html)
  is a snapshot of the price and size of the last trade during extended trading hours and the extended trading hours day
  volume and day turnover

- [x] [Candle](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Candles.Candle.html)
  event with open, high, low, and close prices and other information for a specific period

- [x] [Quote](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.Quote.html)
  is a snapshot of the best bid and ask prices and other fields that change with each quote

- [x] [Profile](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.Profile.html)
  is a snapshot that contains the security instrument description

- [x] [Summary](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.Summary.html)
  is a snapshot of the trading session, including session highs, lows, etc.

- [x] [TimeAndSale](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.TimeAndSale.html)
  represents a trade or other market event with price, such as the open/close price of a market, etc.

- [x] [Greeks](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Options.Greeks.html)
  is a snapshot of the option price, Black-Scholes volatility, and greeks

- [x] [Series](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Options.Series.html)
  is a snapshot of computed values available for all options series for a given underlying symbol based on options
  market prices

- [x] [TheoPrice](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Options.TheoPrice.html)
  is a snapshot of the theoretical option price computation that is periodically performed
  by [dxPrice](http://www.devexperts.com/en/products/price.html) model-free computation

- [x] [Underlying](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Options.Underlying.html)
  is a snapshot of computed values available for an option underlying symbol based on the market’s option prices

- [x] [OptionSale](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.OptionSale.html)
  represents a trade or another market event with the price (for example, market open/close price, etc.) for each option
  symbol listed under the specified `Underlying`

- [x] [TextMessage](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Misc.TextMessage.html)
  is a message event with a text payload: it is neither lasting nor indexed, so the messages are never conflated

- [x] [Message](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Misc.Message.html)
  is a message event with an application-specific attachment, a string in this API: like `TextMessage`, it is never
  conflated

- [x] [OtcMarketsOrder](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.OtcMarketsOrder.html)
  represents an extension of `Order` for the symbols traded on the OTC Markets

- [x] [MarketMaker](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.MarketMaker.html)
  is a snapshot of the aggregated top quotes of a market participant, such as a market maker, for a symbol

- [x] [OrderImbalance](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Market.OrderImbalance.html)
  provides the order book statistics during auctions

- [x] [TextConfiguration](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Misc.TextConfiguration.html)
  is a configuration event with a text payload

- [x] [Configuration](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Misc.Configuration.html)
  is a configuration event with an application-specific attachment, received in .NET as a string

- [x] [NuamOrder](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Custom.NuamOrder.html),
  [NuamTimeAndSale](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Custom.NuamTimeAndSale.html) and
  [NuamTrade](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Custom.NuamTrade.html)
  represent extensions of `Order`, `TimeAndSale` and `Trade` for the symbols traded on the Nuam Exchange

- [x] [DailyCandle](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Candles.DailyCandle.html)
  is an obsolete subclass of `Candle` with the same fields, kept for compatibility

### Subscription Symbols

- [x] String is a string representation of the symbol

- [x] [TimeSeriesSubscriptionSymbol](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.Osub.TimeSeriesSubscriptionSymbol.html)
  represents subscription to time-series events

- [x] [IndexedEventSubscriptionSymbol](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.Osub.IndexedEventSubscriptionSymbol.html)
  represents subscription to a specific source of indexed events

- [x] [WildcardSymbol.ALL](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.Osub.WildcardSymbol.html)
  represents a  *wildcard* subscription to all events of the specific event type

- [x] [CandleSymbol](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Candles.CandleSymbol.html)
  is a symbol used
  with [DXFeedSubscription](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXFeedSubscription.html)
  class to subscribe
  for [Candle](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Events.Candles.Candle.html)
  events

### Subscriptions & Models

- [x] [DXFeedSubscription](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.DXFeedSubscription.html)
  is a subscription for a set of symbols and event types; `SetExecutor` gives one subscription its own
  `InPlaceExecutor`, so that its listeners run on a thread of the application (a UI or game loop) inside
  `ProcessAllPendingTasks`, while the other subscriptions of the endpoint keep its executor;
  `TotalDroppedEvents` counts the events that the subscription lost
  (see [Slow consumers](#slow-consumers))

- [x] [EventQueue](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.EventQueue.html)
  lets a thread of the application poll the events of a subscription instead of receiving them in a listener;
  a shared queue (`EventQueue.CreateShared`, `Attach`, `PollTagged`) serves several subscriptions on one thread and
  gives each event with the tag of its subscription; `WakeUp` ends a poll without closing the queue, and
  `DroppedEvents` counts the events the queue lost; the experimental ready signal (`SetReadySignal`, a Windows event
  or a Linux/macOS file descriptor) wakes an event loop of the host instead of a thread that waits in a poll

- [x] [OrderBookModel](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Models.OrderBookModel.html)
  builds the order book of a symbol from its composite, regional, aggregate and individual orders

- [x] [IndexedEventModel](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Models.IndexedEventModel-1.html)
  is a list of indexed events (such as orders) of a symbol that applies snapshots, transactions and removals

- [x] [TimeSeriesEventModel](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Models.TimeSeriesEventModel-1.html)
  is a list of time series events (such as candles) of a symbol from a time

- [x] [GetLastEvent](https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXFeed.html#getLastEvent-E-)
  returns the last event for the specified event instance
- [x] [GetTimeSeriesPromise](https://docs.dxfeed.com/dxfeed/api/com/dxfeed/api/DXFeed.html#getTimeSeriesPromise-java.lang.Class-java.lang.Object-long-long-)
  requests time series events for the specified event type, symbol, and time range

### IPF & Schedule

- [x] [InstrumentProfile](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Ipf.InstrumentProfile.html)
  represents basic profile information about a market instrument

- [x] [InstrumentProfileReader](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Ipf.InstrumentProfileReader.html)
  reads
  instrument profiles from the stream using Instrument Profile Format (IPF)

- [x] [InstrumentProfileWriter](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Ipf.InstrumentProfileWriter.html)
  writes instrument profiles to a file or a stream using Instrument Profile Format (IPF), compressed with gzip or zip
  by the file name

- [x] [InstrumentProfileCollector](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Ipf.Live.InstrumentProfileCollector.html)
  collects instrument profile updates and provides the live instrument profiles list

- [x] [InstrumentProfileConnection](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Ipf.Live.InstrumentProfileConnection.html)
  connects to an instrument profile URL and reads instrument profiles with support of streaming live updates

- [x] [Schedule](https://docs.dxfeed.com/dxfeed/api/com/dxfeed/schedule/Schedule.html)
  provides an API to retrieving and exploring the trading schedules of various exchanges and different financial
  instrument classes

- [x] [AdditionalUnderlyings](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Glossary.AdditionalUnderlyings.html)
  represents the additional underlyings of an option and the shares per contract (SPC) of each

- [x] [CFI](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Glossary.CFI.html)
  represents and deciphers a Classification of Financial Instruments code (ISO 10962)

- [x] [PriceIncrements](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Glossary.PriceIncrements.html)
  represents the price increments of an instrument and rounds and steps prices by them, with
  [RoundingMode](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Glossary.RoundingMode.html)

### Connections

- [x] [MessageConnectorInfo](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.MessageConnectorInfo.html)
  is a snapshot of a message connector of an endpoint (`DXEndpoint.GetConnectors()`): its kind, state, addresses,
  connection counts and statistics; `DXEndpoint.AddMessageConnectorListener` reports the changes of the states
- [x] [ConnectionError](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Api.ConnectionError.html)
  tells why a connect failed or a connection dropped (`DXEndpoint.GetLastConnectionError()`)

### Runtime

- [x] [RuntimeStatistics](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.RuntimeStatistics.html)
  gives the heap, garbage collection, threads, process CPU time and uptime of the Graal isolate that runs the API
- [x] [BuildInfo](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.BuildInfo.html)
  tells how the Graal Native SDK library was built and what runs it: the QDS version, the runtime vendor, the target
  machine and the garbage collectors
- [x] [SdkVersion](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.SdkVersion.html)
  gives the version of the Graal Native SDK release of the loaded native library
- [x] [IsolateArguments](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.IsolateArguments.html)
  sets the arguments that the Graal isolate is created with, such as the heap size (`-Xmx`) and runtime options
- [x] [Logging](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.Logging.html)
  brings the log of the native library and of the library itself to a .NET callback and sets its level at run time
- [x] [SdkShutdown](https://dxfeed.github.io/dxfeed-graal-net-api/docs/api/DxFeed.Graal.Net.SdkShutdown.html)
  shuts the native library down at the end of the application (see [Shutdown](#shutdown))
