* **\[MDAPI-764]\[.NET]** The thread that makes the first call of the API, and so creates the isolate, detaches from
  the isolate when it exits, like every other thread the API attaches; before, a short-lived first thread stayed
  in the thread list of the isolate.
  * On .NET Framework the thread exit callback is the native `graal_detach_thread` too, so no managed code runs
    when a thread exits: a thread that exited after the application domain of the library was unloaded (as a test
    host does at the end of a run) failed the process with `AppDomainUnloadedException`.
