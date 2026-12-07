* **\[MDAPI-126]\[.NET]** The UI samples clear what they show as soon as the symbol, the source or the start time
  changes, instead of keeping the old data until the new one arrives.
  * `MarketDepthModelSample` and `PriceLevelBookSample` clear both tables when the symbol or the source changes.
  * `CandleChartSample` clears the chart when the symbol or the start time changes.
  * Late updates of a replaced model no longer reach the screen.
