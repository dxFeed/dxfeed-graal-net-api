* **\[MDAPI-788]\[.NET]** `Logging` brings the log of the native library and the failures of the library itself to
  one .NET callback, and sets the level of the log at run time.
    * `Logging.SetListener(Action<LogEntry>)` sets the listener once per process; from then on the native library
      writes nothing to the console or the log files, and the library writes nothing to `Console.Error`.
      `Logging.SetLevel` and `Logging.SetErrLevel` set the levels at any time. Without these calls nothing changes.
    * A `LogEntry` has the level, the time, the thread, the logger, the message, and the class name and the frames of
      the exception, never the message of an exception; the texts of the native library pass the credential masker.
    * The library writes its own failures through one internal log that never prints the message of an exception.
    * New sample `LoggingSample` and the README section "Logging".
