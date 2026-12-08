* **\[MDAPI-770]\[.NET]** An exception thrown by an `InstrumentProfileUpdateListener` no longer ends the process.
    * The exception is caught and printed to the standard error (its type and stack trace); later updates still
      notify the listener.
    * The update listeners are registered per `InstrumentProfileCollector`: a listener added to two collectors is
      notified by both, and removing it from one leaves the other one notifying it. As in Java, a listener added
      twice to one collector is notified twice until it is removed twice (before, the second addition was
      ignored).
    * The library no longer holds every listener ever added for the life of the process.
