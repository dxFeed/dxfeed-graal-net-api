* **\[MDAPI-98]\[.NET]** Added `DXFeed.GetTimeSeriesIfSubscribed`, as `DXFeed.getTimeSeriesIfSubscribed` of the Java
  API: it returns the time-series events of a symbol in a time range from the local cache of the feed, without a
  request to the uplink.
    * The result is an empty list when there is no subscription to the events or they have not arrived yet.
