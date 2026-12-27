* **\[MDAPI-759]\[.NET]** Added `HistoryEndpoint` to download the history of time series events, such as `Candle`
  and `TimeAndSale`, from the candle web service without a feed connection.
  * `HistoryEndpoint.NewBuilder()` sets the address, the user name and the password or an auth token
    (`WithAuthToken(string)` or `WithAuthToken(AuthToken)`), the compression (`HistoryEndpointCompression`) and
    the format (`HistoryEndpointFormat`).
  * `GetTimeSeries<TE>` blocks until the response is parsed; `GetTimeSeriesAsync<TE>` returns a `Task` and
    takes a `CancellationToken`. Both accept the time range in milliseconds or as `DateTimeOffset`.
  * A cancellation of the token completes the task at once, aborts the request and closes its connection. The
    asynchronous requests share a pool of at most 16 threads in the process; further requests wait for a free thread.
  * `WithConnectTimeout` and `WithReadTimeout` of the builder set the timeouts of a request. Without them it waits
    30 seconds for the connection and 60 seconds while the service sends nothing.
  * The credentials never reach `ToString` or the texts of the exceptions. A token with a control character, such as a
    line break at its end, is rejected.
  * Known limitation of the native SDK: the time range is sent in the local time zone of the process without
    naming the zone, and the service reads it in its own zone, so the events may be shifted.
  * `CandleDataSample` downloads the candles and the time and sales with `HistoryEndpoint` instead of parsing
    the CSV response itself.
