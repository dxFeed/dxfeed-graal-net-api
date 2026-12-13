* **\[MDAPI-798]\[.NET]** The package depends on Microsoft.Extensions 10.0 (was 8.0, out of support since November
  2026) and no longer on `Microsoft.Extensions.Configuration.Binder`, which the library did not use.
    * An application on .NET 6 or .NET 7, which gets the `netstandard2.0` build, sees a build warning of
      Microsoft.Extensions that it does not support the framework; `<SuppressTfmSupportBuildWarnings>true</SuppressTfmSupportBuildWarnings>`
      in the project file hides it. .NET Framework 4.6.2 and later, and .NET 8 and later, are supported as before.
    * An application that references a Microsoft.Extensions package or `System.Collections.Immutable` of an older
      version directly gets the package downgrade error NU1605 on restore; it raises that reference to 10.0.x.
    * The Tools use System.CommandLine 3.0 (was a 2022 beta); their options and output are the same.
    * The UI samples use Avalonia 12 and ScottPlot 5.1. `MarketDepthModelSample` and `PriceLevelBookSample` show
      their tables with the DataGrid of Avalonia instead of TreeDataGrid, whose versions for Avalonia 12 need a
      commercial license.
