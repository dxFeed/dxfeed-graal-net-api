* **\[MDAPI-791]\[.NET]** `DXFeedSubscription` has its own executor and returns its decorated symbols, as in the
  Java API.
  * `SetExecutor(InPlaceExecutor)` makes the listeners of one subscription run inside
    `InPlaceExecutor.ProcessAllPendingTasks()`, on the calling thread, without changing the executor of the endpoint;
    `null` resets it, and `GetExecutor()` returns the executor that was set. A subscription that has an `EventQueue`
    cannot take an executor, and a subscription with an executor cannot get a queue.
  * `GetDecoratedSymbols()` returns the symbols as the change events report them: the symbols of a
    `DXFeedTimeSeriesSubscription` are wrapped in a `TimeSeriesSubscriptionSymbol` with its from-time.
