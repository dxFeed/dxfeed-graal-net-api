* **\[MDAPI-769]\[.NET]** The native libraries are looked for only where they are installed: the native assets of
  the package, the directory of `DxFeed.Graal.Net.dll` and the safe directories of Windows. On Windows they are no
  longer looked for in the current directory or `PATH`, where a planted `DxFeedGraalNativeSdk.dll` would load into
  the process. An application that relied on the current directory or `PATH` to find the native library (for
  example, a shadow-copied ASP.NET site with its `bin` on `PATH`) has to put the library next to
  `DxFeed.Graal.Net.dll` or the executable.
  * The release workflow fails for a release or a pre-release without the strong-name key and checks the public
    key token of the package, and the package is checked against `SHA256SUMS` of the GitHub release before it is
    pushed to nuget.org.
