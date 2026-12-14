* **\[MDAPI-797]\[.NET]** `IndexedEventModel` and `TimeSeriesEventModel` apply a large snapshot or transaction in
  O(n log n) instead of O(n²): a snapshot of a long time series, which comes in decreasing order of the index, no
  longer slows down quadratically with its size, and a snapshot far larger than `SizeLimit` drops the extra events at
  once instead of one at a time. The order of the events, the snapshot and transaction flags, the size limit and the
  `EventsChanged` calls are unchanged.
    * `IndexedTxModel` and `TimeSeriesTxModel` with `WithSnapshotProcessing(true)` reduce a snapshot with a typed map
      instead of an untyped `OrderedDictionary`, without boxing the index of each event.
