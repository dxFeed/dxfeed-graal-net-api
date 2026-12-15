* **\[MDAPI-789]\[.NET]** Instrument profiles: the state of an `InstrumentProfileConnection`, reading profiles
  from a stream, and generations of the `InstrumentProfileCollector`, as in the Java API.
    * `InstrumentProfileConnection.GetState`, `AddStateChangeListener`, `RemoveStateChangeListener` and
      `WaitUntilCompleted`. A listener that throws does not stop the connection or the other listeners: the
      exception is logged by its type and stack trace. `Close` removes the listeners.
    * `InstrumentProfileReader.Read(Stream)` and `Read(Stream, address)` read profiles from a stream, plain, zip or
      gzip, detected by the content; the address names the origin of the data in messages about it.
    * `InstrumentProfileGeneration`, `InstrumentProfileCollector.UpdateInstrumentProfiles(profiles, generation)`
      and `RemoveGenerations` remove all profiles of a feed at once; `InstrumentProfileCollector.SetExecutor`
      takes an `InPlaceExecutor` to notify the update listeners on a thread of the application.
    * `InstrumentProfileCollector.UpdateInstrumentProfile` keeps the custom fields of the profile (before, they were
      dropped) and throws `ArgumentNullException` for a `null` profile.
    * `InstrumentProfileCollector.RemoveUpdateListener` no longer deadlocks when it runs while the listener is
      being notified on another thread and the listener calls into the collector.
    * New sample `IpfWriteSample` writes profiles to a file and to a stream and reads them back. `IpfLiveSample`
      waits until the profiles are loaded, prints the profile type instead of the .NET class name, and keeps the
      latest version of a profile that is updated again.
    * `IpfSample` and `OptionChainSample` hide the user and password of the IPF address they print.
