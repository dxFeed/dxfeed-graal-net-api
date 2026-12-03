* **\[MDAPI-591]\[.NET]** On .NET 9 and later, a thread that has called the API detaches from the isolate when it
  exits again.
    * An application that calls the API from many short-lived threads no longer leaks an entry in the thread list of
      the isolate for each thread, so attaching new threads does not get slower over time.
    * The thread exit callback is now `graal_detach_thread` of the native library itself, so no managed code runs when
      a thread exits. .NET Framework keeps the managed callback.
    * A thread keeps its isolate thread, so a call asks the native library for it only on the first call of the
      thread.
