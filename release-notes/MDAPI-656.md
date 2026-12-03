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
