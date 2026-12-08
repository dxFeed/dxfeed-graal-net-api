* **\[MDAPI-762]\[.NET]** `MarketDepthModel` with an aggregation period calls the listener once per aggregation period.
  A snapshot, `SetDepthLimit` or `SetAggregationPeriod` that cancelled a pending timer no longer adds a call from
  the thread pool, and the next changes are not notified twice. `Dispose()` cancels the pending timer: the listener
  is not called after it returns. `SetAggregationPeriod(0)` notifies the pending changes at once.
