* **\[MDAPI-763]\[.NET]** The symbol, aggregation period and batch limit members of `DXFeedSubscription` throw
  `ObjectDisposedException` after `Dispose()`, as its other members do, instead of calling the released native
  subscription, and a concurrent `Dispose()` no longer releases it during such a call.
  * `AddSymbols`, `RemoveSymbols`, `GetSymbols`, `SetSymbols`, `Clear`, `GetAggregationPeriod`,
    `SetAggregationPeriod`, `GetEventsBatchLimit`, `SetEventsBatchLimit` and the properties `AggregationPeriod` and
    `EventsBatchLimit`; on a closed subscription they work as before.
  * `IndexedTxModel.SetSources` and `TimeSeriesTxModel.SetFromTime` on a disposed model throw
    `ObjectDisposedException` too.
