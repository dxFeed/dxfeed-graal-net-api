* **\[MDAPI-694]\[.NET]** The native layer moves from the deprecated `dxfg_*` functions of the Graal Native SDK to
  `dxfg_v4_*`, which the SDK 4.0.0 keeps; the public API and its behaviour do not change.
    * Handles, strings, symbols, events, lists, errors, the in-place executor, system properties and `QdsTools`.
    * Endpoint, its builder and state listener, auth tokens, feed, subscriptions and publisher.
    * Schedules, days, sessions and their filters, time format and time period.
    * Instrument profile reader, collector, connection and custom fields, and the order book service.
