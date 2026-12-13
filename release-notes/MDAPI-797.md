* **\[MDAPI-797]\[.NET]** `IndexedEventModel` and `TimeSeriesEventModel` apply a large snapshot or transaction in
  O(n log n) instead of O(n²): a snapshot of 100 000 events in decreasing order of the index (the order of a time
  series) takes about 20 ms instead of 3.3 s, and a snapshot far larger than `SizeLimit` no longer removes the extra
  events one at a time (100 000 events with a limit of 1 000: 21 ms instead of 24 s). The order of the events, the
  snapshot and transaction flags, the size limit and the `EventsChanged` calls are unchanged.
    * `IndexedTxModel` and `TimeSeriesTxModel` with `WithSnapshotProcessing(true)` reduce a snapshot with a typed map
      instead of an untyped `OrderedDictionary`: a snapshot of 100 000 orders takes 14 ms instead of 35 ms.
