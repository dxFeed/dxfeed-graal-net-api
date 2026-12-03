* **\[MDAPI-678]\[.NET]** Added the message connectors of an endpoint: `DXEndpoint.GetConnectors()`,
  `DXEndpoint.GetLastConnectionError()` and `DXEndpoint.AddMessageConnectorListener`.
    * `GetConnectors()` returns an immutable snapshot of each connector (`MessageConnectorInfo`): the name, kind
      (client socket, server socket, other) and state, the configured and current addresses, the connection counts,
      the statistics, the I/O statistics and the last connection error. The list is empty for an endpoint that is not
      connected, is a local hub or is closed.
    * A connection error (`ConnectionError`) gives the time, the address, a category (DNS, connect failed, read
      timeout, heartbeat timeout, closed by remote, TLS, I/O, other), whether a connection was dropped, and the
      exception class and message.
    * The listener gets a snapshot of a connector after it changes its state, on one thread of the native library
      shared by all the endpoints; it is not called after the endpoint is closed.
    * The I/O statistics are `null` with a native library older than Graal Native SDK 3.18.0. A library older than
      3.14.0 gives a `NotSupportedException`, as does a library whose experimental functions (the connection errors
      and the listener) do not match this API.
