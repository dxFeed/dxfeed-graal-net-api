* **\[MDAPI-715]\[.NET]** The `DailyCandle` event (namespace `DxFeed.Graal.Net.Events.Candles`): a subclass of `Candle`
  with the same fields, obsolete as in Java, for the feeds that still deliver it. Before, a `DailyCandle` from the
  native layer failed with `NotImplementedException`.
