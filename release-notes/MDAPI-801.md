* **\[MDAPI-801]\[.NET]** After a failed creation of the isolate (for example, an unknown isolate argument), every
  later call of the API throws `InvalidOperationException` that says the creation is not retried, with the exception
  of the failure as its inner exception; before, the same exception object was thrown again by every call.
  * A failure to set a system property of `dxfeed.system.properties` or of a `DXFEED_` environment variable while
    the isolate is created now throws that `JavaException`, not an `InvalidOperationException` of a recursive
    creation.
  * When adding a state change listener to an endpoint fails, the listener is not kept: its native handle is released
    and a later removal does nothing.
  * Symbols and symbol lists whose conversion fails no longer leak the native memory converted before the failure.
