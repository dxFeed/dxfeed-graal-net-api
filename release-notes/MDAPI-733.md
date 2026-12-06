* **\[MDAPI-733]\[.NET]** `OrderBookModel` builds the order book of a symbol from its `Order` events, as the Java
  `com.dxfeed.model.market.OrderBookModel` does: `GetBuyOrders()` and `GetSellOrders()` return the orders sorted by
  price.
  * `OrderBookModelFilter` chooses the scopes of the orders: composite, regional, aggregate, individual or their
    combinations. The orders of a more detailed scope hide those of a less detailed one.
  * `LotSize` multiplies the sizes of composite, regional and aggregate orders.
  * `ModelChanged` reports each change of the book. The model runs on a thread of its own: the handlers are called
    there, and calls from other threads wait for it.
  * New sample `OrderBookModelSample` prints the book of orders published to a local hub, or of a symbol of a feed.
