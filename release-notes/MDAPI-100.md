* **\[MDAPI-100]\[.NET]** Added `DXFeedTimeSeriesSubscription` and `DXFeed.CreateTimeSeriesSubscription`, as in the
  Java and C++ APIs, to subscribe to time series events (`Candle`, `TimeAndSale` and other `ITimeSeriesEvent` types)
  from a given time.
    * `FromTime` is the time in milliseconds since the Unix epoch; `SetFromTime(DateTimeOffset)` sets it from a
      `DateTimeOffset`. A new subscription has `long.MaxValue` and receives no events until the time is set.
    * The symbols are subscribed as `TimeSeriesSubscriptionSymbol` with the current from-time. Setting a new time
      subscribes them again and raises `SymbolsAdded` with the new time; setting the same time does nothing.
    * `CreateTimeSeriesSubscription` throws `ArgumentException` for an event type that is not a time series one.
