* **\[MDAPI-97]\[.NET]** Added `DXFeed.GetIndexedEventsIfSubscribed`, as `DXFeed.getIndexedEventsIfSubscribed` of the
  Java API: it returns the indexed events of a symbol and source from the local cache of the feed, without a request
  to the uplink.
    * The result is an empty list when there is no subscription to the events or they have not arrived yet.
