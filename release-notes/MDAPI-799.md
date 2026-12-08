* **\[MDAPI-799]\[.NET]** The NuGet package has a symbol package (`.snupkg`), so a debugger can step into the library
  and fetch its sources by Source Link.
    * Each target framework of the package gets its own XML documentation; before, all three had the same file.
