* **\[MDAPI-677]\[.NET]** Added `BuildInfo.Get()`: how the Graal Native SDK library that runs the API was built and
  what runs it.
    * The version of QDS, the vendor and version of the runtime, the target machine (`-march` of native-image) and the
      names of the garbage collectors, as text for display and records; a value the library does not know is `null`.
    * A native library older than Graal Native SDK 3.19.0 gives a `NotSupportedException`.
