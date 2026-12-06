* **\[MDAPI-728]\[.NET]** The list models `IndexedEventModel<TE>` and `TimeSeriesEventModel<TE>` (namespace
  `DxFeed.Graal.Net.Models`), ports of the Java `IndexedEventModel` and `TimeSeriesEventModel`: the ordered list of
  the events of one symbol (and source, or from a time) that applies snapshots, transactions and removals, with the
  `EventsChanged` event, a size limit, attaching to a feed and `Dispose`.
    * Unlike the Java model, a new from-time of `TimeSeriesEventModel` clears the list and subscribes anew.
    * The `EventModelSample` sample keeps the daily candles and the orders of a symbol in these models.
