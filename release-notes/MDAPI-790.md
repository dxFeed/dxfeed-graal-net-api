* **\[MDAPI-790]\[.NET]** `SdkShutdown` shuts the native library down gracefully at the end of the application:
  `SdkShutdown.Shutdown()` stops the calls of all the listeners, closes all the endpoints (the default ones too),
  event queues and instrument profile connections, and waits for the endpoints; `Shutdown(TimeSpan)` bounds the wait.
  After it, the objects are disposed as usual and the process exits without a callback running into them. See
  [Shutdown](README.md#shutdown).
  * `SdkShutdown.CloseAllAndAwaitTermination()` closes all the endpoints and connections and waits for them, without
    stopping the listeners.
  * A call from a listener or another callback of the native library throws `InvalidOperationException` where the
    library can detect it.
  * The shutdown cannot be undone: listeners added afterwards are never called, event queues created afterwards are
    closed from the start.
