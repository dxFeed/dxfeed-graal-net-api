* **\[MDAPI-673]\[.NET]** Migrated to the Graal Native SDK 3.19.0
  (changes since 3.16.0: https://github.com/dxFeed/dxfeed-graal-native-sdk/blob/main/ReleaseNotes.md).
    * Fixed: `DXEndpoint.CloseAndAwaitTermination` no longer waits forever for an endpoint with an `InPlaceExecutor`.
      While it waits, it runs the pending tasks of the executor on the calling thread, so the listeners of the endpoint
      may be called on that thread.
    * QDS 3.358: the NIO writer of a connection no longer hangs in its selector loop, the thread-local object pool no
      longer keeps every object it hands out, and a closed RMI connection releases its responses; the address
      properties `maxSub` (limits the subscription of a channel of a server address) and `statusPeriod`; the holidays
      of 2027.
    * The native library deserializes only an allow-list of classes (the dxFeed and QD classes, the JDK collections,
      boxed values and exceptions) in the object fields of QD records and the results of `PriceLevelService`: a result
      of another class fails the call.
    * Control characters other than tab, line feed and carriage return in the messages of the log are written as `?`.
