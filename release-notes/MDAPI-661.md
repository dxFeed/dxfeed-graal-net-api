* **\[MDAPI-661]\[.NET]** Added an experimental login handler, which gives the connections an auth token whenever the
  server asks for one and renews the token without a restart: `LoginHandler` and `LoginRequest` in
  `DxFeed.Graal.Net.Auth`.
    * An address selects a handler with `login=callback:<name>` (`LoginHandler.Address()` adds it), for QD endpoints and
      for dxLink. A handler is created with a callback that answers each `LoginRequest` with `Complete()` or `Fail()`,
      during the call or later from any thread, or with an async token provider that runs on the thread pool; both take
      an optional initial token, which is sent without a call.
    * `LoginHandler.SetToken()` replaces the token that the next connections send; `DXEndpoint.Reconnect()` switches a
      live connection to it at once. `Dispose()` fails the pending requests and returns when no callback runs.
    * An exception of the callback or the provider fails the request; the failure message and the line written to
      `Console.Error` name the type of the exception, never its message.
    * The API is experimental: the compiler reports its use as the error `DXFEED0001`, which a project suppresses to opt
      in (see the README section "Authentication"). It needs the Graal Native SDK 3.20.0; an older native library
      throws `NotSupportedException`.
    * New sample: `LoginHandlerSample`.
