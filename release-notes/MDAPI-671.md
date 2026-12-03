* **\[MDAPI-671]\[.NET]** The package targets `netstandard2.0`, `net8.0` and `net10.0`; the `net6.0`, `net7.0` and
  `net9.0` builds are removed. The public API is the same in every build.
    * An application for .NET 6 or 7 now takes the `netstandard2.0` build, one for .NET 9 takes the `net8.0` build,
      one for .NET 10 or later takes the `net10.0` build.
    * The tests run on .NET Framework 4.6.2 and 4.8.1, .NET 8, 10 and 11, and on .NET 6 and 9 with the builds that
      applications on them take; the repository builds with the .NET 11 SDK.
    * The tools and the samples of the release are built for .NET 10 (they were built for .NET 8 and .NET 6), so they
      run only on the OS versions that
      [.NET 10 supports](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md); on macOS these
      may be newer than the versions the library supports.
