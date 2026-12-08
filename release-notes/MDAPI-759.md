* **\[MDAPI-759]\[.NET]** Added `HistoryEndpoint` to download the history of time series events, such as `Candle`
  and `TimeAndSale`, from the candle web service without a feed connection.
  * `HistoryEndpoint.NewBuilder()` sets the address, the user name and the password or an auth token
    (`WithAuthToken(string)` or `WithAuthToken(AuthToken)`), the compression (`HistoryEndpointCompression`) and
    the format (`HistoryEndpointFormat`).
  * `GetTimeSeries<TE>` blocks until the response is parsed; `GetTimeSeriesAsync<TE>` returns a `Task` and
    takes a `CancellationToken`. Both accept the time range in milliseconds or as `DateTimeOffset`.
  * A cancellation completes the task at once, but the request itself runs on its thread until the service answers,
    since the native SDK cannot stop it yet.
  * The credentials never reach `ToString` or the texts of the exceptions.
  * Known limitation of the native SDK: the time range is sent in the local time zone of the process without
    naming the zone, and the service reads it in its own zone, so the events may be shifted.
  * `CandleDataSample` downloads the candles and the time and sales with `HistoryEndpoint` instead of parsing
    the CSV response itself.
