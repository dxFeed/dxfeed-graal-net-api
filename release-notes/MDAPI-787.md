* **\[MDAPI-787]\[.NET]** A slow consumer can detect lost events and ask the server for a lower data rate:
  * `DXFeedSubscription.TotalDroppedEvents` (`GetTotalDroppedEvents()`) counts the events the subscription lost
    because its listeners were slower than the feed; `GetAggregationPeriodInfo()` tells the aggregation period
    applied to its events, as the new `TimePeriodInfo`.
  * `DXEndpoint.GetRequestedAggregationPeriod()` and `SetRequestedAggregationPeriod(TimeSpan?)` request an
    aggregation period from the server, and `GetAggregationPeriodInfo()` tells the periods the server applies.
  * New property constants `DXEndpoint.DXFeedRequestedAggregationPeriodProperty`, `DXFeedStripeProperty` and
    `DXFeedStickySubscriptionProperty`.
  * `EventQueue.DroppedEvents` (`GetDroppedEvents()`) counts the events the queue lost, and `EventQueue.WakeUp()`
    makes the poll in progress, or the next one, return an empty list at once, so a thread that polls with an
    infinite timeout can be stopped without closing the queue.
