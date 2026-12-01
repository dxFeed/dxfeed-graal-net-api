* **\[MDAPI-99]\[.NET]** Added `DXFeed.GetLastEventsAsync` and `DXFeed.GetIndexedEventsAsync`, as
  `DXFeed.getLastEventsPromises` and `DXFeed.getIndexedEventsPromise` of the Java API, and made
  `DXFeed.GetLastEventAsync` and `DXFeed.GetTimeSeriesAsync` complete by a callback.
    * `GetLastEventsAsync` requests the last events of several symbols in one bulk request and returns them in the
      order of the symbols. The task succeeds, fails or is cancelled as a whole: the first failure cancels the requests
      of the other symbols. An empty collection of symbols gives an empty list without a request.
    * `GetIndexedEventsAsync` requests a consistent snapshot of the indexed events of a symbol and source.
    * Behaviour change: `GetLastEventAsync` and `GetTimeSeriesAsync` now complete as soon as the result arrives, by a
      callback of the request, instead of polling it every 100 ms. The cancellation token cancels the request and
      ends the task at once.
    * The tasks of all four methods are completed by the executor of the endpoint. With an endpoint built with an
      `InPlaceExecutor`, a task completes only while that executor runs its tasks (`ProcessAllPendingTasks`): if it is
      never run, the task stays pending until the token is cancelled.
