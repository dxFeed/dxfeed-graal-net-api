## v4.0.0

* **\[MDAPI-858]\[.NET]** **\[BREAKING]** Migrated to Graal Native SDK 4.0.0:
    * `DXEndpoint.Executor()`, deprecated before, is removed: the SDK sets an executor only before an endpoint is built.
      Use `DXEndpoint.Builder.WithExecutor()`.
    * Intel Macs are no longer supported: the SDK has no library for macOS x64, so the package, the tools and the samples
      have none either. An application for them stays on v3.4.0. On Apple silicon use the Arm64 version of .NET: an x64
      process under Rosetta 2 does not work either.
    * The tool `NetTest` has no option `--legacy`: it published through a function that the SDK removed.
    * A native library of the SDK 3.x cannot be used with this version.
* **\[MDAPI-800]\[.NET]** **\[BREAKING]** Types that were public only by an oversight are internal now:
    * The interop types `StringNative`, `Utf8StringMarshaler`, `IndexedEventSourceNative`,
      `IndexedEventSourceTypeNative`, `EventCodeNative` and `EventCodeAttribute`. They have no replacement: an
      application works with the event types, which `DXEndpoint.GetEventTypes()` lists.
    * `SymbolParser`: use `CmdArgsUtil.ParseSymbols()`.
    * `ConcurrentSet<T>`, `AttributeUtil`, `EnumUtil`, `BitUtil` and `PlatformUtils`: use `ConcurrentDictionary`,
      `Attribute.GetCustomAttribute()`, `Enum`, the bit operators, `RuntimeInformation` and `Environment` of .NET.
    * `TimeNanosUtil`: use the properties `Time`, `TimeNanos` and `TimeNanoPart` of the events.
    * `AbstractTxModel<TE>.ProcessEvents()`: publish the events through an endpoint with the role `LocalHub`. With an
      `InPlaceExecutor` (`DXEndpoint.Builder.WithExecutor()`) the model gets them inside `ProcessAllPendingTasks()`.
    * The constructor of `GraalException`: only the library throws it; `GraalException.ErrorCode` stays.
    * The section "From v3 to v4" of the README lists all the removals of this version with their replacements.
* **\[MDAPI-755]\[.NET]** **\[BREAKING]** Removed the members that were marked obsolete before:
    * `DXFeed.GetLasEventIfSubscribed`, the misspelled name: use `DXFeed.GetLastEventIfSubscribed`.
    * `TimeSeriesTxModel<TE>.Builder.WithListener(TxModelListener<TE>)`: use the overload with
      `TimeSeriesTxModelListener<TE>`, whose listener has no source parameter. `WithListener(TxModelListener<TE>)` moved
      from the common base `AbstractTxModel<TE>.Builder<TB, TM>` to `IndexedTxModel<TE>.Builder`: code that builds an
      `IndexedTxModel<TE>` does not change, but has to be compiled again.
    * `Underlying.Expiration`, which the library never set or published: use `Series.Expiration` for the expiration of
      an option series.
* **\[MDAPI-851]\[.NET]** The archive of the samples for Windows no longer contains the debug symbols of the native
  libraries of SkiaSharp and HarfBuzzSharp (100 MB unpacked), which came with Avalonia 12 in v3.4.0. The samples work as
  before.

## v3.4.0

* **\[MDAPI-847]\[.NET]** The exception of `InstrumentProfileReader.ReadFromFile(address, token)` no longer shows the
  token when it has a line break, for example at the end of a token read from a file. The HTTP client of Java rejects
  such a token before it is sent and puts it into the text of the exception, which applications often log. If this
  happened to a token of yours, replace the token.
    * The value of an `Authorization:` or `Proxy-Authorization:` header is now masked too in the exceptions and the log
      messages of the native library and in the output of the Diagnose tool.
* **\[MDAPI-842]\[.NET]** `TapeWriter` calls the `dxfg_v4_qtp_*` functions of the Graal Native SDK instead of the
  `dxfg_v4_tape_*` ones, which SDK 3.21.0 deprecates. The API and the bytes of the tapes are the same.
    * An application that replaces the native library of the package needs version 3.21.0 or later of it for the tape
      writer. With an older one `TapeWriter.IsAvailable` is `false`, and opening a tape throws a
      `NotSupportedException`.
* **\[MDAPI-824]\[.NET]** The API is built on Graal Native SDK 3.21.1 with QDS 3.360.
    * New order sources `OrderSource.TSX`, `tsx`, `TSXV` and `tsxv` of the Toronto Stock Exchange and the TSX Venture
      Exchange. `Order` events are publishable on all four; `TSX` and `TSXV` have a full order book.
    * **Behavior change:** endpoints with the roles `StreamFeed`, `StreamPublisher` and `LocalHub` now take the
      defaults of their properties from the system properties (`SystemProperty`), as the other roles do; before, they
      ignored them. A property set in the builder takes precedence, so set there a property that must not follow the
      system one, for example `WithProperty(DXEndpoint.DXEndpointEventTimeProperty, "false")`.
    * `TapeWriter.Open` writes compressed (`.gz`, `.zip`) and split tapes and takes more options of QD.
      `TapeRecord.All` includes the records `Message` and `Configuration` with a field of the new type
      `TapeSerialType.SerialObject`, so the numbers of the records after them changed. A text or csv tape rejects these
      two records with a `TapeException`: a loop over `TapeRecord.All` that writes such a tape must leave them out.
    * `HistoryEndpoint` passes symbols with `&`, `#` or spaces correctly.
    * **Deprecated:** macOS x64 (`osx-x64`). Graal Native SDK 3.22.0 removes its library, so a later version of the
      API, on that SDK, will have neither the library nor the tools and samples for `osx-x64`. This version supports
      it as before.
* **\[MDAPI-812]\[.NET]** `CandleSymbol` of a `null` symbol no longer throws `NullReferenceException` from `Equals`
  and `GetHashCode`, so it can be compared and put into a set or a dictionary; two such symbols are equal.
  `Candle.EventSymbol` of a `null` candle symbol is now `null`, as for the other events, instead of the string
  `"null"` (which a published candle sent as the symbol `"null"`).
* **\[MDAPI-810]\[.NET]** On .NET Framework an application domain that uses the API can be unloaded without closing its
  endpoints. Before, the first callback of the native library into the unloaded domain ended the process with an
  `AppDomainUnloadedException`. Now the library calls `SdkShutdown.Shutdown()` for the domain when it is unloaded: its
  listeners stop, and its endpoints and connections are closed. The other domains are not affected, and a new domain
  can use the API. See "Application domains of .NET Framework" in the README.
    * `SdkShutdown.Shutdown()` first cancels the `DXFeed` requests that are not complete: their tasks fail with a
      `JavaException`, and so do the requests made afterwards, unless their result is available at once. Before, such a
      task could stay incomplete forever, and a request to an endpoint created after the shutdown still worked.
    * The state change listeners of `DXEndpoint` and `InstrumentProfileConnection` and the update listeners of
      `InstrumentProfileCollector` can be collected as soon as they are removed. Before, they waited for the garbage
      collector of the native library.
    * An application that replaces the native library of the package needs version 3.21.0 or later of it for the
      requests of `DXFeed` that return a task.
* **\[MDAPI-808]\[.NET]** A received `Candle` no longer parses its candle symbol again for every event: the symbols
  of received candles are parsed once and shared by the events of each symbol. Receiving a candle allocates
  144 bytes instead of about 1 KB and runs about 20 times faster on .NET 8 and on .NET Framework; with more
  candle symbols than the library keeps parsed (4 096), the symbols beyond them are parsed as before.
* **\[MDAPI-806]\[.NET]** `Underlying.Expiration` is marked obsolete and will be removed in the next major version.
  The underlying has no expiration of its own, so neither the native event nor the Java API carries it: the library
  never set the property and did not publish it. The expiration of an option series is `Series.Expiration`.
* **\[MDAPI-802]\[.NET]** `DXFeedSubscription.GetSymbols` called while another thread adds, removes, sets or clears
  the symbols of the same subscription no longer crashes the process. These calls on one subscription now run one at
  a time, together with `Close`, the aggregation period and events batch limit setters and adding or removing a change
  handler, so that a change handler may read or change the symbols while another thread changes them.
* **\[MDAPI-801]\[.NET]** After a failed creation of the isolate (for example, an unknown isolate argument), every
  later call of the API throws `InvalidOperationException` that says the creation is not retried, with the exception
  of the failure as its inner exception; before, the same exception object was thrown again by every call.
  * A failure to set a system property of `dxfeed.system.properties` or of a `DXFEED_` environment variable while
    the isolate is created now throws that `JavaException`, not an `InvalidOperationException` of a recursive
    creation.
  * When adding a state change listener to an endpoint fails, the listener is not kept: its native handle is released
    and a later removal does nothing.
  * Symbols and symbol lists whose conversion fails no longer leak the native memory converted before the failure.
* **\[MDAPI-799]\[.NET]** Each target framework of the NuGet package has its own XML documentation; before, all three
  had the same file, that of the framework built last.
  * The NuGet package has a symbol package (`.snupkg`) on nuget.org and on the GitHub release: a debugger steps into
    the library, with its sources fetched from GitHub by Source Link.
* **\[MDAPI-798]\[.NET]** The package depends on Microsoft.Extensions 10.0 (was 8.0, out of support since November
  2026) and no longer on `Microsoft.Extensions.Configuration.Binder`, which the library did not use.
    * An application on .NET 6 or .NET 7, which gets the `netstandard2.0` build, sees a build warning of
      Microsoft.Extensions that it does not support the framework; `<SuppressTfmSupportBuildWarnings>true</SuppressTfmSupportBuildWarnings>`
      in the project file hides it. .NET Framework 4.6.2 and later, and .NET 8 and later, are supported as before.
    * An application that references a Microsoft.Extensions package or `System.Collections.Immutable` of an older
      version directly gets the package downgrade error NU1605 on restore; it raises that reference to 10.0.x.
    * The Tools use System.CommandLine 3.0 (was a 2022 beta); their options and output are the same.
    * The UI samples use Avalonia 12 and ScottPlot 5.1. `MarketDepthModelSample` and `PriceLevelBookSample` show
      their tables with the DataGrid of Avalonia instead of TreeDataGrid, whose versions for Avalonia 12 need a
      commercial license.
* **\[MDAPI-797]\[.NET]** `IndexedEventModel` and `TimeSeriesEventModel` apply a large snapshot or transaction in
  O(n log n) instead of O(n²): a snapshot of a long time series, which comes in decreasing order of the index, no
  longer slows down quadratically with its size, and a snapshot far larger than `SizeLimit` drops the extra events at
  once instead of one at a time. The order of the events, the snapshot and transaction flags, the size limit and the
  `EventsChanged` calls are unchanged.
    * `IndexedTxModel` and `TimeSeriesTxModel` with `WithSnapshotProcessing(true)` reduce a snapshot with a typed map
      instead of an untyped `OrderedDictionary`, without boxing the index of each event.
* **\[MDAPI-796]\[.NET]** The strings of the events are decoded from the native UTF-8 with one allocation instead
  of two and without a call into the runtime for every byte, so receiving events allocates less and takes less time:
  mapping a `TimeAndSale` with its four strings allocates about a third less memory and runs about 1.3 times faster
  on .NET 8 and about 3 times faster on .NET Framework. Strings sent to the native code are encoded straight into
  the native memory, without an intermediate array.
* **\[MDAPI-792]\[.NET]** A shared `EventQueue` serves several subscriptions on one polling thread.
    * `EventQueue.CreateShared()` creates a queue with no subscription; `Attach(subscription, tag)` attaches
      subscriptions to it, and `PollTagged` returns each event with the tag of its subscription (`TaggedEvent`).
      `Poll` returns the events of all the subscriptions without their tags.
    * A subscription leaves a shared queue only by being closed; the queue stays open then. As for a bound queue,
      attach a subscription before its symbols are added if it is attached to a feed.
    * Experimental (`DXFEED0001`): `EventQueue.SetReadySignal(EventWaitHandle)` on Windows and
      `SetReadySignal(int fileDescriptor)` on Linux and macOS give the queue an OS object that the native library
      makes ready whenever the queue has work, so an event loop of the host (a UI toolkit, a game engine) waits for it
      with its other sources and polls with a zero timeout; `ClearReadySignal()` removes it. The object stays owned
      by the caller; the queue keeps the handle of a Windows event open until it no longer writes to it.
* **\[MDAPI-791]\[.NET]** `DXFeedSubscription` has its own executor and returns its decorated symbols, as in the
  Java API.
  * `SetExecutor(InPlaceExecutor)` makes the listeners of one subscription run inside
    `InPlaceExecutor.ProcessAllPendingTasks()`, on the calling thread, without changing the executor of the endpoint;
    `null` resets it, and `GetExecutor()` returns the executor that was set. A subscription that has an `EventQueue`
    cannot take an executor, and a subscription with an executor cannot get a queue.
  * `GetDecoratedSymbols()` returns the symbols as the change events report them: the symbols of a
    `DXFeedTimeSeriesSubscription` are wrapped in a `TimeSeriesSubscriptionSymbol` with its from-time.
* **\[MDAPI-790]\[.NET]** `SdkShutdown` shuts the native library down gracefully at the end of the application:
  `SdkShutdown.Shutdown()` stops the calls of all the listeners, closes all the endpoints (the default ones too),
  event queues and instrument profile connections, and waits for the endpoints; `Shutdown(TimeSpan)` bounds the wait.
  After it, the objects are disposed as usual and the process exits without a callback running into them. See
  [Shutdown](README.md#shutdown).
  * `SdkShutdown.CloseAllAndAwaitTermination()` closes all the endpoints and connections and waits for them, without
    stopping the listeners.
  * A call from a listener or another callback of the native library throws `InvalidOperationException` where the
    library can detect it.
  * The shutdown cannot be undone: listeners added afterwards are never called, event queues created afterwards are
    closed from the start.
* **\[MDAPI-789]\[.NET]** Instrument profiles: the state of an `InstrumentProfileConnection`, reading profiles
  from a stream, and generations of the `InstrumentProfileCollector`, as in the Java API.
    * `InstrumentProfileConnection.GetState`, `AddStateChangeListener`, `RemoveStateChangeListener` and
      `WaitUntilCompleted`. A listener that throws does not stop the connection or the other listeners: the
      exception is logged by its type and stack trace. `Close` removes the listeners.
    * `InstrumentProfileReader.Read(Stream)` and `Read(Stream, address)` read profiles from a stream, plain, zip or
      gzip, detected by the content; the address names the origin of the data in messages about it.
    * `InstrumentProfileGeneration`, `InstrumentProfileCollector.UpdateInstrumentProfiles(profiles, generation)`
      and `RemoveGenerations` remove all profiles of a feed at once; `InstrumentProfileCollector.SetExecutor`
      takes an `InPlaceExecutor` to notify the update listeners on a thread of the application.
    * `InstrumentProfileCollector.UpdateInstrumentProfile` keeps the custom fields of the profile (before, they were
      dropped) and throws `ArgumentNullException` for a `null` profile.
    * `InstrumentProfileCollector.RemoveUpdateListener` no longer deadlocks when it runs while the listener is
      being notified on another thread and the listener calls into the collector.
    * New sample `IpfWriteSample` writes profiles to a file and to a stream and reads them back. `IpfLiveSample`
      waits until the profiles are loaded, prints the profile type instead of the .NET class name, and keeps the
      latest version of a profile that is updated again.
    * `IpfSample` and `OptionChainSample` hide the user and password of the IPF address they print.
* **\[MDAPI-788]\[.NET]** `Logging` brings the log of the native library and the failures of the library itself to
  one .NET callback, and sets the level of the log at run time.
    * `Logging.SetListener(Action<LogEntry>)` sets the listener once per process; from then on the native library
      writes nothing to the console or the log files, and the library writes nothing to `Console.Error`.
      `Logging.SetLevel` and `Logging.SetErrLevel` set the levels at any time. Without these calls nothing changes.
    * A `LogEntry` has the level, the time, the thread, the logger, the message, and the class name and the frames of
      the exception, never the message of an exception; the texts of the native library pass the credential masker.
    * The library writes its own failures through one internal log that never prints the message of an exception.
    * New sample `LoggingSample` and the README section "Logging".
* **\[MDAPI-787]\[.NET]** A slow consumer can detect lost events and ask the server for a lower data rate:
  * `DXFeedSubscription.TotalDroppedEvents` (`GetTotalDroppedEvents()`) counts the events the subscription lost
    because its listeners were slower than the feed; `GetAggregationPeriodInfo()` tells the aggregation period
    applied to its events, as the new `TimePeriodInfo`.
  * `DXEndpoint.GetRequestedAggregationPeriod()` and `SetRequestedAggregationPeriod(TimeSpan?)` request an
    aggregation period from the server, and `GetAggregationPeriodInfo()` tells the periods the server applies.
  * New property constants `DXEndpoint.DXFeedRequestedAggregationPeriodProperty`, `DXFeedStripeProperty` and
    `DXFeedStickySubscriptionProperty`.
  * `EventQueue.DroppedEvents` (`GetDroppedEvents()`) counts the events the queue lost, and `EventQueue.WakeUp()`
    makes the poll in progress, or the next one, return an empty list at once, so a thread that polls with an
    infinite timeout can be stopped without closing the queue.
* **\[MDAPI-770]\[.NET]** An exception thrown by an `InstrumentProfileUpdateListener` no longer ends the process.
    * The exception is caught and printed to the standard error (its type and stack trace); later updates still
      notify the listener.
    * The update listeners are registered per `InstrumentProfileCollector`: a listener added to two collectors is
      notified by both, and removing it from one leaves the other one notifying it. As in Java, a listener added
      twice to one collector is notified twice until it is removed twice (before, the second addition was
      ignored).
    * The library no longer holds every listener ever added for the life of the process.
* **\[MDAPI-769]\[.NET]** The native libraries are looked for only where they are installed: the native assets of
  the package, the directory of `DxFeed.Graal.Net.dll` and the safe directories of Windows. On Windows they are no
  longer looked for in the current directory or `PATH`, where a planted `DxFeedGraalNativeSdk.dll` would load into
  the process. An application that relied on the current directory or `PATH` to find the native library (for
  example, a shadow-copied ASP.NET site with its `bin` on `PATH`) has to put the library next to
  `DxFeed.Graal.Net.dll` or the executable.
  * The release workflow fails for a release or a pre-release without the strong-name key and checks the public
    key token of the package, and the package is checked against `SHA256SUMS` of the GitHub release before it is
    pushed to nuget.org.
* **\[MDAPI-767]\[.NET]** `AuthToken.ToString()` returns the scheme and a mask, such as `Basic ****`, instead of the
  credential, so a token written to a log, a message or an exception text no longer leaks; the debugger shows the
  same text and does not expand `Value`, `Password`, `HttpAuthorization` or the native handle.
    * This deliberately differs from the Java API, whose `AuthToken.toString()` returns the credential. Use
      `HttpAuthorization` for the value of the HTTP `Authorization` header, or `Scheme` and `Value`.
* **\[MDAPI-766]\[.NET]** Credentials are masked in more error texts, and a string with a NUL character is rejected
  before it reaches the native code.
    * One masker hides credentials in the message, class name and Java stack trace of `JavaException`, in the
      messages of `TapeException` that come from the native code, and in the output of the Tools. It also masks keys
      that end with `password`, `token`, `secret` or `apikey` (`keyStorePassword=`, `access_token=`), `username=`,
      `auth=` and `authorization=`, a key at the start of the text, a password with `,` or `)` inside a property
      block, and `user:password@host` without a scheme or with `/` in the password.
    * A string with a NUL character passed to the native code (an address, a symbol, a token, a system property)
      throws `ArgumentException`. Before, the native code used only the part before the NUL.
* **\[MDAPI-765]\[.NET]** `IndexedEventModel`, `TimeSeriesEventModel` and `MarketDepthModel` call their handlers
  after the lock of the model is released. A handler may wait for another thread that reads or changes the model
  (`GetEvents()`, `Count`, `GetDepthLimit()`, `SizeLimit`, `SetDepthLimit`) without a deadlock, and a slow handler no
  longer blocks the readers of the model. The handlers of one model are still never called concurrently and see the
  changes in order; changes made while a handler runs are reported together by its next call, and a handler that
  changes the model gets that call after it returns, not inside the change.
  * `MultipleMarketDepthSample`: `MultipleMarketDepthModel` disposes a removed model and calls its own listener outside
    its lock, which the listeners of the models take too; before, `RemoveSymbol` could wait forever for a model whose
    listener waited for that lock.
* **\[MDAPI-764]\[.NET]** The thread that makes the first call of the API, and so creates the isolate, detaches from
  the isolate when it exits, like every other thread the API attaches; before, a short-lived first thread stayed
  in the thread list of the isolate.
  * On .NET Framework the thread exit callback is the native `graal_detach_thread` too, so no managed code runs
    when a thread exits: a thread that exited after the application domain of the library was unloaded (as a test
    host does at the end of a run) failed the process with `AppDomainUnloadedException`.
* **\[MDAPI-763]\[.NET]** The symbol, aggregation period and batch limit members of `DXFeedSubscription` throw
  `ObjectDisposedException` after `Dispose()`, as its other members do, instead of calling the released native
  subscription, and a concurrent `Dispose()` no longer releases it during such a call.
  * `AddSymbols`, `RemoveSymbols`, `GetSymbols`, `SetSymbols`, `Clear`, `GetAggregationPeriod`,
    `SetAggregationPeriod`, `GetEventsBatchLimit`, `SetEventsBatchLimit` and the properties `AggregationPeriod` and
    `EventsBatchLimit`; on a closed subscription they work as before.
  * `IndexedTxModel.SetSources` and `TimeSeriesTxModel.SetFromTime` on a disposed model throw
    `ObjectDisposedException` too.
* **\[MDAPI-762]\[.NET]** `MarketDepthModel` with an aggregation period calls the listener once per aggregation period.
  A snapshot, `SetDepthLimit` or `SetAggregationPeriod` that cancelled a pending timer no longer adds a call from
  the thread pool, and the next changes are not notified twice. `Dispose()` cancels the pending timer: the listener
  is not called after it returns. `SetAggregationPeriod(0)` notifies the pending changes at once.
* **\[MDAPI-761]\[.NET]** A listener that throws or an event that cannot be mapped no longer loses a batch of events
  for the other listeners, and a `TxModelListener` that throws no longer breaks the transactions of `IndexedTxModel`
  and `TimeSeriesTxModel`.
  * `DXFeedSubscription` delivers each batch to every listener even when one of them throws; the exception is
    written to `Console.Error` by its type and stack frames, without its message.
  * An event that the library cannot map, such as an event type of a newer native SDK, is skipped and the other
    events of its batch are delivered; the first such event of each event code and exception type is written to
    `Console.Error`.
  * When a `TxModelListener` throws, the next transaction of that source holds only its own events and is not
    taken for a snapshot, and the other events and sources of the batch are still delivered.
* **\[MDAPI-759]\[.NET]** Added `HistoryEndpoint` to download the history of time series events, such as `Candle`
  and `TimeAndSale`, from the candle web service without a feed connection.
  * `HistoryEndpoint.NewBuilder()` sets the address, the user name and the password or an auth token
    (`WithAuthToken(string)` or `WithAuthToken(AuthToken)`), the compression (`HistoryEndpointCompression`) and
    the format (`HistoryEndpointFormat`).
  * `GetTimeSeries<TE>` blocks until the response is parsed; `GetTimeSeriesAsync<TE>` returns a `Task` and
    takes a `CancellationToken`. Both accept the time range in milliseconds or as `DateTimeOffset`.
  * A cancellation of the token completes the task at once, aborts the request and closes its connection. The
    asynchronous requests share a pool of at most 16 threads in the process; further requests wait for a free thread.
  * `WithConnectTimeout` and `WithReadTimeout` of the builder set the timeouts of a request. Without them it waits
    30 seconds for the connection and 60 seconds while the service sends nothing.
  * The credentials never reach `ToString` or the texts of the exceptions. A token with a control character, such as a
    line break at its end, is rejected.
  * Known limitation of the native SDK: the time range is sent in the local time zone of the process without
    naming the zone, and the service reads it in its own zone, so the events may be shifted.
  * `CandleDataSample` downloads the candles and the time and sales with `HistoryEndpoint` instead of parsing
    the CSV response itself.
* **\[MDAPI-757]\[.NET]** On macOS the thread exit callback that detaches native threads declares the pthread TLS
  key with its real size (`pthread_key_t` is 8 bytes there, not 4), so registering the key no longer writes past
  a 4-byte variable.

## v3.3.0

* **\[MDAPI-751]\[.NET]** `OtcMarketsOrder.ToString()` prints the flags of the order (`open`, `unsolicited`,
  `saturated`, `autoEx` and `NMS`) as `True` or `False`. Before, it printed the same bit-mask constants for every
  order: `open=1, unsolicited=2, saturated=16, autoEx=32, NMS=64`.
* **\[MDAPI-733]\[.NET]** `OrderBookModel` builds the order book of a symbol from its `Order` events, as the Java
  `com.dxfeed.model.market.OrderBookModel` does: `GetBuyOrders()` and `GetSellOrders()` return the orders sorted by
  price.
  * `OrderBookModelFilter` chooses the scopes of the orders: composite, regional, aggregate, individual or their
    combinations. The orders of a more detailed scope hide those of a less detailed one.
  * `LotSize` multiplies the sizes of composite, regional and aggregate orders.
  * `ModelChanged` reports each change of the book. The model runs on a thread of its own: the handlers are called
    there, and calls from other threads wait for it.
  * New sample `OrderBookModelSample` prints the book of orders published to a local hub, or of a symbol of a feed.
* **\[MDAPI-732]\[.NET]** New sample: `SimpleOrderBookSample`, a console order book of a symbol and an order source
  (`Order` events through `IndexedTxModel`) that prints its top levels with the scope of each order every second.
* **\[MDAPI-731]\[.NET]** Added the `Diagnose` tool: it checks the way to the data of an address step by step (DNS, a
  TCP connect to each IP address, the states and connection errors of the endpoint, the first events of each type) and
  prints a verdict (`DATA`, `PARTIAL DATA`, `CONNECTED, NO DATA`, `CANNOT CONNECT`, `CANNOT RESOLVE`) with a hint, as
  the Diagnose tools of the C++, Go and Rust APIs do. The verdict is the exit code; `--compare` checks a second address,
  `--report` writes the output to a file. Logins, user names, passwords and tokens are hidden in the output and the
  report.
* **\[MDAPI-730]\[.NET]** `TapeWriter` (namespace `DxFeed.Graal.Net.Tape`) writes QD tapes, binary or text, from
  records and fields of the QD scheme, without an endpoint: the tape writer of the Graal Native SDK 3.20.0, whose
  functions are experimental. The tape has the bytes that QD writes for the same records and reads back as any tape.
  * `TapeRecord` and `TapeField` list the records and fields of the scheme with their `TapeSerialType`; a record
    is written by calls (`BeginRecord`, the setters, `EndRecord`, or `WriteRecord`) or in a batch (`WriteBatch`).
  * Errors are `TapeException` with a `TapeErrorCode`, an unknown record or field included; `Close` reports the last
    error of the file.
  * New sample `TapeWriterSample` writes quotes to a tape that `ConvertTapeFileSample` reads.
* **\[MDAPI-729]\[.NET]** `InstrumentProfileWriter` (namespace `DxFeed.Graal.Net.Ipf`) writes instrument profiles to a
  file (`WriteToFile`) or a stream (`Write`) in the Instrument Profile Format, as the Java writer does: a header of the
  used fields, the custom fields included, for each type of the profiles, CSV quoting of values with commas, quotes and
  line breaks, and the `##COMPLETE` tag at the end. A name that ends with `.gz` gives gzip data, one that ends with
  `.zip` gives a zip archive with one entry. `InstrumentProfileReader` reads the output back.
* **\[MDAPI-728]\[.NET]** The list models `IndexedEventModel<TE>` and `TimeSeriesEventModel<TE>` (namespace
  `DxFeed.Graal.Net.Models`), ports of the Java `IndexedEventModel` and `TimeSeriesEventModel`: the ordered list of
  the events of one symbol (and source, or from a time) that applies snapshots, transactions and removals, with the
  `EventsChanged` event, a size limit, attaching to a feed and `Dispose`.
    * Unlike the Java model, a new from-time of `TimeSeriesEventModel` clears the list and subscribes anew.
    * The `EventModelSample` sample keeps the daily candles and the orders of a symbol in these models.
* **\[MDAPI-727]\[.NET]** The `Message` event (namespace `DxFeed.Graal.Net.Events.Misc`): a message with an
  application-specific attachment that is neither lasting nor indexed, so the messages are never conflated. The
  attachment is a string: an attachment of another type published from Java is received as its string representation.
  It can be subscribed to and published like the other events.
* **\[MDAPI-726]\[.NET]** The `Configuration` event (namespace `DxFeed.Graal.Net.Events.Misc`): a lasting event
  with an application-specific attachment and a version. The attachment is a string: an attachment of another type
  that a Java publisher sends is received as its string representation. It can be subscribed to and published like
  the other events.
* **\[MDAPI-725]\[.NET]** `DXFeed.GetLastEventIfSubscribed` is the correctly spelled name of
  `DXFeed.GetLasEventIfSubscribed`. The old name still works, is marked obsolete and will be removed in the next major
  version.
* **\[MDAPI-722]\[.NET]** `CandleSymbol` removes the default value of every attribute from the normalized symbol, as
  the C++ API does: `IBM{=t}`, `IBM{a=m}`, `IBM{price=last}`, `IBM{pl=NaN}` and `IBM{tho=false}` are now the same
  candle symbol as `IBM`. The session attribute `tho` is read as in Java: any value other than `true` in any case
  means the default session. Before, these symbols kept the default value, and `IBM{tho=foo}` threw `FormatException`.
* **\[MDAPI-719]\[.NET]** `ToString()` of the events prints numbers with the invariant culture, as Java does:
  `high52WeekPrice=360.83` and `NaN` on every machine. Before, a culture with a comma decimal separator printed
  `360,83` and a localized NaN. The period and price level attributes of a candle symbol are culture-independent too.
* **\[MDAPI-718]\[.NET]** `DXPublisher.GetSubscription(Type)` returns the subscription of the publisher to an event type:
  the symbols that the clients of the endpoint subscribe to. A publisher can now publish only what is asked for.
  * `DXPublisherSubscription` implements `IObservableSubscription` and raises `SymbolsAdded`, `SymbolsRemoved` and
    `SubscriptionClosed`. Each added handler first receives the symbols already subscribed.
  * The subscription closes with its endpoint; `GetSubscription` returns one instance per event type.
  * New sample `PublishProfilesSample` publishes a profile for every subscribed `*:TEST` symbol.
* **\[MDAPI-717]\[.NET]** `MarketEventSymbols` got the members of the Java class it lacked: `BuildSpreadSymbol`, which
  builds the canonical spread symbol (`=2*A+B-C`) from the ratios of the legs, `GetExchangesByPattern`, which returns
  the exchange codes matching a character class, and the constants `ExchangesPattern`, `SupportedExchanges` and
  `DefaultExchanges`.
* **\[MDAPI-716]\[.NET]** Added `CandleDataType`, the candle symbol attribute `dt` that selects the data used to build
  the candles: `Source`, `Tho`, `All`, `Rth`, `Eth` or any other value, the default `Undefined` leaving the choice to
  the chart server. `CandleSymbol.DataType` returns it, and the normalized candle symbol drops the default value, as
  in Java: `AAPL{=d,dt=}` becomes `AAPL{=d}`.
* **\[MDAPI-715]\[.NET]** The `DailyCandle` event (namespace `DxFeed.Graal.Net.Events.Candles`): a subclass of `Candle`
  with the same fields, obsolete as in Java, for the feeds that still deliver it. Before, a `DailyCandle` from the
  native layer failed with `NotImplementedException`.
* **\[MDAPI-714]\[.NET]** The Nuam Exchange events `NuamOrder`, `NuamTimeAndSale` and `NuamTrade` with the
  `NuamOrderType` and `NuamTimeInForceType` enums (namespace `DxFeed.Graal.Net.Events.Custom`): extensions of `Order`,
  `TimeAndSale` and `Trade` with the Nuam Exchange data, as in Java.
  `OrderSource.IsPublishable(typeof(NuamOrder))` is `true` for `DEFAULT`, `NUAM` and `nuam`.
* **\[MDAPI-713]\[.NET]** The `OrderImbalance` event with the `ImbalanceSide` and `AuctionType` enums (namespace
  `DxFeed.Graal.Net.Events.Market`): the order book statistics during auctions, such as the paired and imbalance sizes
  and the near and far prices. As in Java, it is a market event with an order source, neither lasting nor indexed.
  `OrderSource.IsPublishable(typeof(OrderImbalance))` is `true` for `DEFAULT`, `NTV`, `ARCA` and `NUAM`.
* **\[MDAPI-712]\[.NET]** The `TextConfiguration` event (namespace `DxFeed.Graal.Net.Events.Misc`): a lasting event
  with a text payload, a version, a time and a sequence. It can be subscribed to and published like the other events.
* **\[MDAPI-711]\[.NET]** The `MarketMaker` event (namespace `DxFeed.Graal.Net.Events.Market`): an indexed event with
  the aggregated top bid and ask of a market participant. The exchange code and the market maker id (Java
  `getMarketMaker()`, here `MarketMakerId`) are packed into the index. It can be subscribed to and published like the
  other events.
* **\[MDAPI-706]\[.NET]** `JavaException` hides credentials in its message and Java stack trace: the user info of a URL
  (`http://****@host`) and the values of the `user`, `password`, `login` and `token` properties. Before, a failed read
  of instrument profiles from `http://user:password@host/...` showed the password.
* **\[MDAPI-694]\[.NET]** The native layer moves from the deprecated `dxfg_*` functions of the Graal Native SDK to
  `dxfg_v4_*`, which the SDK 4.0.0 keeps; the public API and its behaviour do not change.
    * Handles, strings, symbols, events, lists, errors, the in-place executor, system properties and `QdsTools`.
    * Endpoint, its builder and state listener, auth tokens, feed, subscriptions and publisher.
    * Schedules, days, sessions and their filters, time format and time period.
    * Instrument profile reader, collector, connection and custom fields, and the order book service.
* **\[MDAPI-661]\[.NET]** Documented in the README section "Authentication": several endpoints of one `LoginHandler`
  that connect at the same time while it has no current token may leave one of them without data until the QD server
  closes the connection after its authentication timeout; give the handler an initial token, or connect the other
  endpoints after the first one has logged in.
* **\[MDAPI-126]\[.NET]** The UI samples clear what they show as soon as the symbol, the source or the start time
  changes, instead of keeping the old data until the new one arrives.
  * `MarketDepthModelSample` and `PriceLevelBookSample` clear both tables when the symbol or the source changes.
  * `CandleChartSample` clears the chart when the symbol or the start time changes.
  * Late updates of a replaced model no longer reach the screen.
* **\[MDAPI-125]\[.NET]** `TimeSeriesTxModel<TE>.Builder.WithListener` takes the new `TimeSeriesTxModelListener<TE>`,
  which receives the events and the snapshot flag without an `IndexedEventSource`: time series events have no
  sources. The overload with `TxModelListener<TE>` still works, is marked obsolete and will be removed in the next
  major version.
* **\[MDAPI-111]\[.NET]** New sample: `RequestProfileSample`, which requests the last `Profile` of a symbol with
  `DXFeed.GetLastEventAsync` and prints it.
* **\[MDAPI-110]\[.NET]** New sample: `TimeAndSalesSample`, an Avalonia window with the last trades of a symbol
  (`TimeAndSale` events through `IndexedTxModel`) and the description of the instrument from its `Profile`.
* **\[MDAPI-105]\[.NET]** The `TextMessage` event (namespace `DxFeed.Graal.Net.Events.Misc`): a message with a text
  payload that is neither lasting nor indexed, so the messages are never conflated. It can be subscribed to and
  published like the other events, and the tools and samples that take all the event types include it.
* **\[MDAPI-40]\[.NET]** Added `OnDemandService` for the replay of the tick-by-tick history of market data through an
  endpoint of the role `OnDemandFeed` or `Feed`: `Replay`, `Pause`, `SetSpeed`, `StopAndResume`, `StopAndClear` and
  the state properties, with the changes reported by the `PropertyChanged` event.
    * New sample: `OnDemandSample`.

## v3.2.0

* **\[MDAPI-690]\[.NET]** Migrated to the Graal Native SDK 3.20.0
  (changes since 3.19.0: https://github.com/dxFeed/dxfeed-graal-native-sdk/blob/main/ReleaseNotes.md).
    * QDS 3.359 and its default trading schedules: US equities trade 23/5 from Sunday 2026-12-06 21:00 ET, which opens
      the trade date 2026-12-07. The trading day of `NewYorkETH`, `XNAS`, `EquityUS`, `ARCX` and the other US equity
      venues, and the day of `OPRA` and `OPRA15`, end at 20:15 ET instead of midnight; the pre-market session of
      `NewYorkETH`, `XNAS`, `EquityUS` and `ARCX` starts at 21:00 ET of the previous day. The default schedules apply to
      every date, so with this version a trading day before 2026-12-07 ends at 20:15 ET too, and an older version gives
      the old days and sessions after 2026-12-06 21:00 ET. New schedules: `XMOD`, `NEON`, `XCNQ`, `Gettex`,
      `Gettex_CERT`, `OPRA_GTH_EQ`, `OPRA15_GTH_IDX` and `OPRA15_GTH_ETF`; `XTSE` is in the time zone `Canada/Eastern`
      and has an after-market session from 16:15 to 17:00.
    * The native libraries are built with GraalVM 25.6: GraalVM Community 25.6.5.1, and Oracle GraalVM 25.6.5.1 for
      `DxFeed.Graal.Native.Oracle` and `DxFeed.Graal.Native.Oracle.G1`; macOS x64 stays on GraalVM Community for
      JDK 25.0.1.
    * `BuildInfo.Gc` gives `G1 GC` with `DxFeed.Graal.Native.Oracle.G1` instead of `null`.
    * A dxlink endpoint no longer prints `SLF4J: Failed to load class "org.slf4j.impl.StaticLoggerBinder"` and two more
      lines to stderr.
    * An address with `[login=callback:<password>]`, a basic login of a user named `callback`, now selects a login
      handler of the native library with that name and fails to connect, since there is none: give such a user with
      `user=` and `password=` instead.
    * Documented: with `DxFeed.Graal.Native.Oracle.G1`, a wrong value of a heap or GC option of `IsolateArguments`
      (`-Xmx64q`, also `-XX:MaxHeapSize`, `-XX:ParallelGCThreads` and the others listed there) ends the process with the
      exit code 1 instead of throwing; the Qds `connect` tool with a tape and the stream or history contract drops the
      records that the tape cannot write in time; `DXPublisher.PublishEvents` drops the events of a closed endpoint
      silently.
    * README: the NuGet badge shows the latest stable version of `DxFeed.Graal.Net` on nuget.org instead of a version
      written by the release script, and a new badge shows the version of the Graal Native SDK that the package depends
      on; a test of the release scripts checks that this badge matches the `DxFeed.Graal.Native` version of the
      project.
* **\[MDAPI-679]\[.NET]** PerfTest reports the used heap and the young and full GC counts and times of the Graal isolate
  from `RuntimeStatistics`; a value the GC does not give (a native package built with the G1 GC) is shown as `n/a`.
* **\[MDAPI-678]\[.NET]** Added the message connectors of an endpoint: `DXEndpoint.GetConnectors()`,
  `DXEndpoint.GetLastConnectionError()` and `DXEndpoint.AddMessageConnectorListener`.
    * `GetConnectors()` returns an immutable snapshot of each connector (`MessageConnectorInfo`): the name, kind
      (client socket, server socket, other) and state, the configured and current addresses, the connection counts,
      the statistics, the I/O statistics and the last connection error. The list is empty for an endpoint that is not
      connected, is a local hub or is closed.
    * A connection error (`ConnectionError`) gives the time, the address, a category (DNS, connect failed, read
      timeout, heartbeat timeout, closed by remote, TLS, I/O, other), whether a connection was dropped, and the
      exception class and message.
    * The listener gets a snapshot of a connector after it changes its state, on one thread of the native library
      shared by all the endpoints; it is not called after the endpoint is closed.
    * The I/O statistics are `null` with a native library older than Graal Native SDK 3.18.0. A library older than
      3.14.0 gives a `NotSupportedException`, as does a library whose experimental functions (the connection errors
      and the listener) do not match this API.
* **\[MDAPI-677]\[.NET]** Added `BuildInfo.Get()`: how the Graal Native SDK library that runs the API was built and
  what runs it.
    * The version of QDS, the vendor and version of the runtime, the target machine (`-march` of native-image) and the
      names of the garbage collectors, as text for display and records; a value the library does not know is `null`.
    * A native library older than Graal Native SDK 3.19.0 gives a `NotSupportedException`.
* **\[MDAPI-673]\[.NET]** Migrated to the Graal Native SDK 3.19.0
  (changes since 3.16.0: https://github.com/dxFeed/dxfeed-graal-native-sdk/blob/main/ReleaseNotes.md).
    * Fixed: `DXEndpoint.CloseAndAwaitTermination` no longer waits forever for an endpoint with an `InPlaceExecutor`.
      While it waits, it runs the pending tasks of the executor on the calling thread, so the listeners of the endpoint
      may be called on that thread.
    * QDS 3.358: the NIO writer of a connection no longer hangs in its selector loop, the thread-local object pool no
      longer keeps every object it hands out, and a closed RMI connection releases its responses; the address
      properties `maxSub` (limits the subscription of a channel of a server address) and `statusPeriod`; the holidays
      of 2027.
    * The native library deserializes only an allow-list of classes (the dxFeed and QD classes, the JDK collections,
      boxed values and exceptions) in the object fields of QD records and the results of `PriceLevelService`: a result
      of another class fails the call.
    * Control characters other than tab, line feed and carriage return in the messages of the log are written as `?`.
* **\[MDAPI-671]\[.NET]** The package targets `netstandard2.0`, `net8.0` and `net10.0`; the `net6.0`, `net7.0` and
  `net9.0` builds are removed. The public API is the same in every build.
    * An application for .NET 6 or 7 now takes the `netstandard2.0` build, one for .NET 9 takes the `net8.0` build,
      one for .NET 10 or later takes the `net10.0` build.
    * The tests run on .NET Framework 4.6.2 and 4.8.1, .NET 8, 10 and 11, and on .NET 6 and 9 with the builds that
      applications on them take; the repository builds with the .NET 11 SDK.
    * The tools and the samples of the release are built for .NET 10 (they were built for .NET 8 and .NET 6), so they
      run only on the OS versions that
      [.NET 10 supports](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md); on macOS these
      may be newer than the versions the library supports.
* **\[MDAPI-670]\[.NET]** Fixed a crash on thread exit ("Attempt to execute managed code after the .NET runtime
  thread state has been destroyed") of an application built for .NET 8 or earlier that runs on .NET 9 or later.
    * The thread exit callback is now chosen by the runtime, not by the target framework of the application.
* **\[MDAPI-661]\[.NET]** Added an experimental login handler, which gives the connections an auth token whenever the
  server asks for one and renews the token without a restart: `LoginHandler` and `LoginRequest` in
  `DxFeed.Graal.Net.Auth`.
    * An address selects a handler with `login=callback:<name>` (`LoginHandler.Address()` adds it), for QD endpoints and
      for dxLink. A handler is created with a callback that answers each `LoginRequest` with `Complete()` or `Fail()`,
      during the call or later from any thread, or with an async token provider that runs on the thread pool; both take
      an optional initial token, which is sent without a call.
    * `LoginHandler.SetToken()` replaces the token that the next connections send; `DXEndpoint.Reconnect()` switches a
      live connection to it at once. `Dispose()` fails the pending requests and returns when no callback runs.
    * An exception of the callback or the provider fails the request; the failure message and the line written to
      `Console.Error` name the type of the exception, never its message.
    * The API is experimental: the compiler reports its use as the error `DXFEED0001`, which a project suppresses to opt
      in (see the README section "Authentication"). It needs the Graal Native SDK 3.20.0; an older native library
      throws `NotSupportedException`.
    * New sample: `LoginHandlerSample`.
* **\[MDAPI-656]\[.NET]** Added the `NetTest` tool of the NetTest specification `nettest/1` of the Graal Native SDK,
  the event queue of a subscription, the arguments of the Graal isolate and the version of the Graal Native SDK; fixed
  the time of a received `Quote` and the `TimeNanos` setters.
    * `Tools NetTest p|c <address> -S <symbols> [options]` publishes generated `Trade`, `TimeAndSale` or `Quote` events
      or receives them and measures the end-to-end lag, with the output lines, the summary file, the `/metrics`
      endpoint and the exit codes of the NetTest of the other dxFeed APIs. It has the optional features `isolate`
      (`-X` options), `legacy`, `quote` and `delivery` (`--delivery poll`); see the README for its differences from
      the specification.
        * Credentials in the address and in the `-D` properties are shown as `***` in the summary file and in the
          messages of the tool.
    * `EventQueue` lets a thread of the application poll the events of a `DXFeedSubscription` instead of receiving
      them in a listener on a thread of the native library: `Poll(timeout, maxEvents)` returns the events in order, an
      empty list after the timeout and `null` once the subscription or the queue is closed. Until the next poll the
      lasting events (such as `Quote`) are conflated to the last event of each symbol. A native library older than
      Graal Native SDK 3.13.0 gives a `NotSupportedException`.
    * `IsolateArguments.Set(...)` sets the arguments that the isolate is created with (`-Xmx`, `-Xms`, `-Xmn`, `-Xss`,
      `-XX:` options and `-D` system properties); it must be called before the first call to the API. An unknown
      `-XX:` option fails the creation with a `GraalException`; with the native package built with the G1 garbage
      collector, a wrong heap size ends the process instead, so check the sizes first.
    * `SdkVersion.Get()` returns the version of the Graal Native SDK release of the loaded native library, such as
      `3.19.0`; it also creates the isolate, so it shows at a chosen point whether the isolate arguments are accepted.
    * `DXPublisher.PublishEvents` publishes through the v4 functions of the native library.
    * The `Time` and `TimeNanos` of a received `Quote` lost their milliseconds, since the bid and ask times arrive in
      whole seconds; they now keep the milliseconds of the native event.
    * The `TimeNanos` setters of `Trade`, `TradeETH`, `TimeAndSale`, `OptionSale` and the orders (`Order`,
      `AnalyticOrder`, `SpreadOrder`, `OtcMarketsOrder`) set `Time` to the milliseconds of the given nanoseconds
      instead of their nanosecond part.
* **\[MDAPI-591]\[.NET]** On .NET 9 and later, a thread that has called the API detaches from the isolate when it
  exits again.
    * An application that calls the API from many short-lived threads no longer leaks an entry in the thread list of
      the isolate for each thread, so attaching new threads does not get slower over time.
    * The thread exit callback is now `graal_detach_thread` of the native library itself, so no managed code runs when
      a thread exits. .NET Framework keeps the managed callback.
    * A thread keeps its isolate thread, so a call asks the native library for it only on the first call of the
      thread.
* **\[MDAPI-532]\[.NET]** Added `RuntimeStatistics.Get()`: the runtime statistics of the Graal isolate that runs the
  API and of its process.
    * The heap (used, committed, max, and the eden, survivor and old pools), the young and full GC counts and times,
      the threads (live, peak, daemon, started), the CPU time of the process, the uptime, the allocated bytes and the
      available processors.
    * A value is `-1` when the platform or the garbage collector does not give it: the pool and GC values with a native
      package built with the G1 GC, the allocated bytes with GraalVM 25.5.
    * The values are read one by one, not as an atomic snapshot; the counts and times are cumulative since the isolate
      started.
    * A native library older than Graal Native SDK 3.17.0 gives a `NotSupportedException`.
* **\[MDAPI-231]\[.NET]** Added the unitary order sources `OrderSource.COMPOSITE`, `REGIONAL` and `AGGREGATE` of the
  Java and C++ APIs, which represent both sides of a book; a subscription without a source uses them instead of the
  `_BID` / `_ASK` pairs when the system property `dxscheme.unitaryOrderSource` is `true`.
    * Fixed: `OrderSource.IsSpecialSourceId` accepts the ids 1–9 as in Java, so `OrderBase.EventSource` reads the
      source of an order from these sources instead of throwing `ArgumentException`.
    * Added the built-in sources `dex`, `bzx`, `ocea`, `IGC` / `igc`, `EDX` / `edx`, `NUAM` / `nuam`, `MOON` / `moon`,
      `OTCM` / `otcm`, `BOSS` / `boss` and `NEO` / `neo`; `NUAM` has a full order book.
* **\[MDAPI-166]\[.NET]** Added the glossary types of the Java and C++ APIs in the `DxFeed.Graal.Net.Glossary`
  namespace: `AdditionalUnderlyings`, `CFI` and `PriceIncrements`, which work with the `AdditionalUnderlyings`, `CFI`
  and `PriceIncrements` texts of `InstrumentProfile`.
    * `AdditionalUnderlyings` parses the text (`Parse`), builds it from symbols and SPCs (`FromMap`) and gives the SPC
      of a symbol (`GetSpc`); the static `GetSpc(text, symbol)` reads the SPC without creating an object.
    * `CFI` parses a CFI code (`Parse`, `FromIntCode`), gives its category, group and type predicates, and deciphers
      the code into `CFI.Value` and `CFI.Attribute` objects (`Decipher`, `Describe`).
    * `PriceIncrements` parses the increments (`Parse`, `FromIncrement`, `FromIncrements`), gives the increment and
      precision of a price, and rounds (`RoundPrice`) and steps (`IncrementPrice`) prices; the new `RoundingMode`
      enum has the values of `java.math.RoundingMode`.
    * The objects are immutable and thread-safe and need no disposal. A `null` or empty input gives `Empty`. Invalid
      input throws `ArgumentException`, and `RoundingMode.Unnecessary` on an inexact price throws
      `ArithmeticException`, with the Java exception as the inner exception.
* **\[MDAPI-102]\[.NET]** Added the events `SymbolsAdded`, `SymbolsRemoved`, `SubscriptionClosed` and
  `ConfigurationChanged` to `DXFeedSubscription`, as `ObservableSubscriptionChangeListener` of the Java API, and made
  `Close()` the end of life of a subscription, as in the C++ API.
    * A new `SymbolsAdded` handler first receives the symbols that the subscription already has. The handlers run
      synchronously on the thread that changes the subscription.
    * `Close()` raises `SubscriptionClosed` once and removes all handlers; a closed subscription is released by its
      feed. `Close()` is thread-safe, and calling it again does nothing.
    * Behaviour change: `Dispose()` now closes the subscription through `Close()`, so it raises `SubscriptionClosed`,
      and then releases the native resources. Before, it already closed the subscription natively, without events.
    * The listeners and handlers are not called after `Close()` returns: it waits for their calls in progress on other
      threads, and the events that arrive later are dropped. Called on a thread inside a listener or a handler of any
      subscription, it does not wait, so those calls may still end after it returns.
    * On a closed subscription, adding an event listener or a handler does nothing and does not throw.
* **\[MDAPI-101]\[.NET]** Added the public constructors of `DXFeedSubscription` and attaching a subscription to
  feeds: `DXFeed.AttachSubscription`, `DXFeed.DetachSubscription`, `DXFeed.DetachSubscriptionAndClear`,
  `DXFeedSubscription.Attach` and `DXFeedSubscription.Detach`, as in the Java and C++ APIs.
    * A constructed subscription receives no events until it is attached to a feed; it may be attached to several
      feeds. Attaching it twice, attaching a closed one or detaching one that is not attached does nothing.
    * A feed keeps an attached subscription alive until it is detached or closed or the endpoint closes; `Close()`
      detaches a subscription from every feed. The feed of a closed endpoint holds no subscription.
    * `Attach`, `Detach` and `Close()` are thread-safe: concurrent calls never leave a feed holding a subscription
      that is not attached, also when they are called from listeners and handlers.
    * `DetachSubscriptionAndClear` keeps the symbols of the subscription; with a local hub endpoint its listeners
      receive no empty events.
    * `DXFeedSubscription` is no longer sealed, so a class may derive from it; it has no virtual members to override.
* **\[MDAPI-100]\[.NET]** Added `DXFeedTimeSeriesSubscription` and `DXFeed.CreateTimeSeriesSubscription`, as in the
  Java and C++ APIs, to subscribe to time series events (`Candle`, `TimeAndSale` and other `ITimeSeriesEvent` types)
  from a given time.
    * `FromTime` is the time in milliseconds since the Unix epoch; `SetFromTime(DateTimeOffset)` sets it from a
      `DateTimeOffset`. A new subscription has `long.MaxValue` and receives no events until the time is set.
    * The symbols are subscribed as `TimeSeriesSubscriptionSymbol` with the current from-time. Setting a new time
      subscribes them again and raises `SymbolsAdded` with the new time; setting the same time does nothing.
    * `CreateTimeSeriesSubscription` throws `ArgumentException` for an event type that is not a time series one.
* **\[MDAPI-99]\[.NET]** Added `DXFeed.GetLastEventsAsync` and `DXFeed.GetIndexedEventsAsync`, as
  `DXFeed.getLastEventsPromises` and `DXFeed.getIndexedEventsPromise` of the Java API, and made
  `DXFeed.GetLastEventAsync` and `DXFeed.GetTimeSeriesAsync` complete by a callback.
    * `GetLastEventsAsync` requests the last events of several symbols in one bulk request and returns them in the
      order of the symbols. The task succeeds, fails or is cancelled as a whole: the first failure cancels the requests
      of the other symbols. An empty collection of symbols gives an empty list without a request.
    * `GetIndexedEventsAsync` requests a consistent snapshot of the indexed events of a symbol and source.
    * Behaviour change: `GetLastEventAsync` and `GetTimeSeriesAsync` now complete as soon as the result arrives, by a
      callback of the request, instead of polling it every 100 ms. The cancellation token cancels the request and
      ends the task at once.
    * The tasks of all four methods are completed by the executor of the endpoint. With an endpoint built with an
      `InPlaceExecutor`, a task completes only while that executor runs its tasks (`ProcessAllPendingTasks`): if it is
      never run, the task stays pending until the token is cancelled.
* **\[MDAPI-98]\[.NET]** Added `DXFeed.GetTimeSeriesIfSubscribed`, as `DXFeed.getTimeSeriesIfSubscribed` of the Java
  API: it returns the time-series events of a symbol in a time range from the local cache of the feed, without a
  request to the uplink.
    * The result is an empty list when there is no subscription to the events or they have not arrived yet.
* **\[MDAPI-97]\[.NET]** Added `DXFeed.GetIndexedEventsIfSubscribed`, as `DXFeed.getIndexedEventsIfSubscribed` of the
  Java API: it returns the indexed events of a symbol and source from the local cache of the feed, without a request
  to the uplink.
    * The result is an empty list when there is no subscription to the events or they have not arrived yet.

## v3.1.0

* **\[MDAPI-523]\[.NET]** Migrated to the Graal Native SDK 3.16.0
  (changes since 3.2.10: https://github.com/dxFeed/dxfeed-graal-native-sdk/blob/main/ReleaseNotes.md).
    * TLS certificates: the native library now trusts the root CAs of JDK 25.0.5 instead of those of JDK 22
      (unless the application sets `javax.net.ssl.trustStore`), so it no longer trusts the roots that the JDK has
      removed or distrusted since then (CVE-2026-91403, CVE-2026-114820; see v3.15.0 in the Graal Native SDK release
      notes).
    * Minimum macOS versions: 11 on x64 and 14 on Arm64 (required by the Graal Native SDK since 3.7.0).
    * Added `DXEndpoint.Builder.WithExecutor`. `DXEndpoint.Executor` is obsolete and will be removed in the next major
      version.
    * The native library can optionally be replaced with the Oracle GraalVM builds `DxFeed.Graal.Native.Oracle` and
      `DxFeed.Graal.Native.Oracle.G1` of the same version; their pages on nuget.org show how.

## v3.0.1
* Fix fob prop for dxlink scheme

## v3.0.0
* [MDAPI-396] Strong-Named Build for DxFeed.Graal.Net

## v2.8.1
* [MDAPI-383] Migration of NuGet packages from JFrog to NuGet.org

## v2.8.0
* [MDAPI-313] [.NET] Implement ORCS API.
* [MDAPI-312] [.NET] Implement DXFeedSubscription::get|setAggregationPeriod, get|setEventsBatchLimit methods
* Added `TradeId` field for events: `Trade`, `TradeETH` and `TimeAndSale`.
* Graal Native SDK version has been updated to 3.2.0.

## v2.7.1
* [MDAPI-273] [.NET] Attempt to execute managed code after the .NET runtime thread state has been destroyed

## v2.7.0
* [MDAPI-171] [.NET] Optimize OptionChainsBuilder for performance in .NET compared to Java

## v2.6.0
* [MDAPI-96] [.NET] Retrieve latest events from feed

## v2.5.2
* [MDAPI-165] [.NET] DxFeed.Graal.Net.Schedules.GetNextSession does not return null if no session exists

## v2.5.1
* [MDAPI-124] [.NET] Remove the ability to pass multiple sources for PriceLeveBookSample
  - To work with multiple sources, the MarketDepthModel should be used.

## v2.5.0
* [MDAPI-121] [.NET] Publish samples with the release
* [MDAPI-123] [.NET] Add the ability to set Java System Properties
  - Now any Java Properties can be set either through setting environment variables
    or using the dxfeed.system.properties file
  - All properties that are set via environment variables must be prefixed with DXFEED_
  - By default, the dxfeed.system.properties file is looked for in the runtime directory,
    but the path to it can also be set by setting the environment variable
    DXFEED_dxfeed.system.properties=/path/to/file
  - For separate configuration of endpoints with the role of feed, ondemand, publisher,
    dxfeed.properties and dxpublisher.properties files are also used respectively,
    properties set in these files have higher priority than dxfeed.system.properties,
    but only properties related to the endpoint can be set there
  - Example of setting environment variables for Linux and macOS:
    env DXFEED_dxfeed.address=demo.dxfeed.com:7300 ./app
  - Example of setting environment variables for Windows:
    cmd /v/c "set DXFEED_dxfeed.address=demo.dxfeed.com:7300&& app.exe"
  - The configuration sources are applied in the following order, with each successive source
    overwriting values from the previous one:
     1) dxfeed.system.properties
     2) Environment Variables
     3) Direct calls to System.setProperty in source code, in the order in which they were called.
  - The configuration dxfeed.properties and dxpublisher.properties files will be applied exactly as it was before.
    The order is as follows:
    1) System Property Provider (environment var or dxfeed.system.properties file or call System.setProperty)
    2) dxfeed.properties and dxpublisher.properties
    3) Direct call from the endpoint builder (DXEdnpoint.Builder.WithProperty)

* [MDAPI-116] [.NET] Add PriceLevelBookSample

## v2.4.1
* [MDAPI-120] [.NET] Current target does not support the CPU features that are required by the image

## v2.4.0
* [MDAPI-118] [.NET] IndexedTxModel does not work with Regional and Composite sources
* [MDAPI-112] [.NET] Add LastEventsConsole API sample
* [MDAPI-42] [.NET] Implement OptionChain

## v2.3.0
* [MDAPI-115] [.NET] Add IncOrderSnapshot sample
* [MDAPI-81] [.NET] Add MultipleMarketDepth sample
* [MDAPI-93] [.NET] Add DxFeedMarketDepth sample
* [MDAPI-109] [.NET] Add DxFeedCandleChart API sample
* [MDAPI-107] [.NET] Implement TimeSeriesTxModel
* [MDAPI-106] [.NET] Implement IndexedTxModel
* [MDAPI-92] [.NET] Implement MarketDepthModel
* [MDAPI-66] [.NET] Failed to build solution on Visual Studio 2022

## v2.2.0
* [MDAPI-25] [.NET] [IPF] Implement custom fields in InstrumentProfile
* [MDAPI-22] [.NET] CandleWebService API sample

## v2.1.0
* [MDAPI-21] [Java] [SDK] NoSuchMethodError exception when creating a monitoring endpoint
* [MDAPI-19] [.NET] [IPF] Allow set Bearer token for authentication

## v2.0.2
* Feature: Add DxFeedReconnectSample
* Fix: Schedule memory leak

## v2.0.1
* Fix: Exception when closing an app under .NET Framework

## v2.0.0
* Build all samples into one directory to reduce the size on disk
* Keep only self-contained builds for DxFeed.Graal.Net.Tools
* Add compatibility with netstandard 2.0
  - BACKWARD-INCOMPATIBLE CHANGE:
  The list of event flags moves from the IIndexedEvent interface to the new EventFlags class.
  - BACKWARD-INCOMPATIBLE CHANGE:
  Method GetEventTypes moves from the IEventType interface to DXEndpoint class.
* Fix copyright header in Utils
* Fix build warnings
* Bump StyleCop.Analyzers
* Fix CodeQL workflow

## v1.3.1
* Fix receiving Greeks and TheoPrice via dxLink

## v1.3.0
* Bump GraalVM to JDK 22.0.1
* Add OtcMarketsOrder and #pink source
* Add Schedule
* Fix an error when the isolate was not created in the main thread
* Add Custom Marshalers and Graal parsers
* Add TimeFormat, TimePeriod and SymbolParser
* Add GetSymbols and SetSymbols for DXFeedSubscription

## v1.2.1
* Improve TimeSeriesEventAsync public API

## v1.2.0
* Add TimeSeriesEventAsync

## v1.1.0
* Add qds-tools
* Add force-stream options for tools
* Fix sample for dxLink in Readme

## v1.0.0
* Reduce memory consumption
* Improve performance
* Fix token-based authorization in dxLink
* Bump DxFeed.Graal.Native.SDK

## v0.8.0
* Update README.MD
* Add dependencies and third party license
* Fix DocFX template

## v0.7.0
* Change lifetime management for objects created by GraalVM
* Add builds for net7.0 and net8.0

## v0.6.0
* Bump DxFeed.Graal.Native.SDK
* Add IpfConnection

## v0.5.0
* Add InstrumentProfileReader

## v0.4.0
* Fix: Readme and docs

## v0.3.0
* Feature: Add Help Tool
* Feature: Add Help articles
* Feature: Add LatencyTest tool
* Fix: CandleSymbol
* Feature: Add Candle Sample
* Fix: Update readme

## v0.2.1
* Feature: Add CodeQL analysis CI/CD step
* Feature: Add DocFX generation
* Fix: Update readme
* Feature: Add docs (available at https://dxfeed.github.io/dxfeed-graal-net-api/)

## v0.2.0
* Feature: Bump DxFeed.Graal.Native version to 0.3.3
* Feature: Bump QD version to 3.316
* Refactor: Rework event mappers (now we can convert to/from native)
* Feature: Add DXPublisher (now we can publish events)
* Feature: Add WriteTapFile sample
* Feature: Add option tape to DxFeed.Graal.Net.Tools (now we can tape events to file)
* Feature: Add OptionSale market event
* Fix: AnalyticOrder market event parsing
* Feature: Add new field to Profile market event
* Fix: Isolate and IsolateThread now correct attach/detach
* Feature: Add ThreadExitManager for manage IsolateThread
* Feature: Add PlatformUtil to identify the current platform
* Refactor: Rework native handle, now use SafeHandle class
* Feature: Add CmdArgUtils and improve sample (moved argument parsing to a separate class)
* Feature: Add publishing Tools to CI/CD (include self-contained version)
* Fix: ThreadExitManager. Workaround. Some linux distro have "libpthread.so.0" instead of "libpthread.so"
* Feature: Add ConvertTapeFile sample
* Feature: Add DXFeedFileParser sample
* Feature: Add DXFeedSample sample
* BREAKING_CHANGES: Rename DxFeed.Instance method to DxFeed.GetInstance, for more consistency

## v0.1.0
* Feature: Add new events type (Candle, Profile, Summary, Greeks, Series, TheoPrice, Underlying)
* Fix: Implement safe dispose for the DxEdnpoint
* Fix: Complete to-do tasks in the Utils namespace
* Fix: Complete to-do tasks in the DxEndpoint class
* Feature: Add unit tests for DxEndpoint
* Feature: Improve TimeFormat utils (no new instances are created for the same format, add added the ability to parse sting)
* Feature: Add new tools to measure performance (PerfTools)
* Feature: Add CandleSymbol (all candle attributes and market event symbols)
* Feature: Add release cycle to CI/CD
* Doc: Improve documentation
