* **\[MDAPI-799]\[.NET]** Each target framework of the NuGet package has its own XML documentation; before, all three
  had the same file, that of the framework built last.
  * The NuGet package has a symbol package (`.snupkg`) on nuget.org and on the GitHub release: a debugger steps into
    the library, with its sources fetched from GitHub by Source Link.
