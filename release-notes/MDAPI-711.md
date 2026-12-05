* **\[MDAPI-711]\[.NET]** The `MarketMaker` event (namespace `DxFeed.Graal.Net.Events.Market`): an indexed event with
  the aggregated top bid and ask of a market participant. The exchange code and the market maker id (Java
  `getMarketMaker()`, here `MarketMakerId`) are packed into the index. It can be subscribed to and published like the
  other events.
