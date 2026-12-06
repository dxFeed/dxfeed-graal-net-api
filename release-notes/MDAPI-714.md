* **\[MDAPI-714]\[.NET]** The Nuam Exchange events `NuamOrder`, `NuamTimeAndSale` and `NuamTrade` with the
  `NuamOrderType` and `NuamTimeInForceType` enums (namespace `DxFeed.Graal.Net.Events.Custom`): extensions of `Order`,
  `TimeAndSale` and `Trade` with the Nuam Exchange data, as in Java.
  `OrderSource.IsPublishable(typeof(NuamOrder))` is `true` for `DEFAULT`, `NUAM` and `nuam`.
