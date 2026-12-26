* **\[MDAPI-810]\[.NET]** On .NET Framework an application domain that uses the API can be unloaded without closing its
  endpoints. Before, the first callback of the native library into the unloaded domain ended the process with an
  `AppDomainUnloadedException`. Now the library calls `SdkShutdown.Shutdown()` for the domain when it is unloaded: its
  listeners stop, and its endpoints and connections are closed. The other domains are not affected, and a new domain
  can use the API. See "Application domains of .NET Framework" in the README.
    * `SdkShutdown.Shutdown()` first cancels the `DXFeed` requests that are not complete: their tasks fail with a
      `JavaException`, and so do the requests made afterwards, unless their result is available at once. Before, such a
      task could stay incomplete forever, and a request to an endpoint created after the shutdown still worked.
    * The state change listeners of `DXEndpoint` and `InstrumentProfileConnection` and the update listeners of
      `InstrumentProfileCollector` can be collected as soon as they are removed. Before, they waited for the garbage
      collector of the native library.
    * An application that replaces the native library of the package needs version 3.21.0 or later of it for the
      requests of `DXFeed` that return a task.
