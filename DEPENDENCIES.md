# Dependencies

The packages that the projects reference directly, with their versions and licences. The project files are the source
of truth; this list is updated with them.

## DxFeed.Graal.Net (the NuGet package)

| Package                                                                                                                                    | Version     | Licence |
|--------------------------------------------------------------------------------------------------------------------------------------------|-------------|---------|
| [DxFeed.Graal.Native](https://www.nuget.org/packages/DxFeed.Graal.Native) ([Graal Native SDK](https://github.com/dxFeed/dxfeed-graal-native-sdk)) | 3.20.0      | MPL-2.0 |
| [Microsoft.Extensions.Caching.Memory](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Memory)                                   | 10.0.15     | MIT     |
| [Microsoft.Extensions.Configuration](https://www.nuget.org/packages/Microsoft.Extensions.Configuration)                                     | 10.0.15     | MIT     |
| [Microsoft.Extensions.Configuration.EnvironmentVariables](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.EnvironmentVariables) | 10.0.15     | MIT     |
| [Microsoft.Extensions.Configuration.Ini](https://www.nuget.org/packages/Microsoft.Extensions.Configuration.Ini)                             | 10.0.15     | MIT     |
| [System.Collections.Immutable](https://www.nuget.org/packages/System.Collections.Immutable)                                                 | 10.0.15     | MIT     |
| [StyleCop.Analyzers](https://www.nuget.org/packages/StyleCop.Analyzers) (build only, not a dependency of the package)                       | 1.3.180     | MIT     |

The Microsoft.Extensions packages follow the 10.0 line: it is the newest line that has assets for every target
framework of the library (`netstandard2.0`, `net8.0`, `net10.0`); the 11.0 line has no `net8.0` assets.

The Graal Native SDK is a native library built with GraalVM from the dxFeed Java API. NuGet sees it as one package
without dependencies, so `dotnet list package --vulnerable` does not cover what it contains: the Java libraries inside
it are audited in the repository of the SDK, and an SDK update here is a manual change with its own release note.

## DxFeed.Graal.Net.Tools

| Package                                                                    | Version | Licence |
|----------------------------------------------------------------------------|---------|---------|
| [CommandLineParser](https://www.nuget.org/packages/CommandLineParser)      | 2.9.1   | MIT     |
| [System.CommandLine](https://www.nuget.org/packages/System.CommandLine)    | 3.0.0   | MIT     |

## Tests

| Package                                                                                                                    | Version | Licence    |
|----------------------------------------------------------------------------------------------------------------------------|---------|------------|
| [coverlet.collector](https://www.nuget.org/packages/coverlet.collector)                                                    | 10.1.1  | MIT        |
| [Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk)                                            | 17.13.0 | MIT        |
| [Microsoft.NETFramework.ReferenceAssemblies](https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies) (`net462`, `net481` only) | 1.0.3   | MIT        |
| [NodaTime](https://www.nuget.org/packages/NodaTime)                                                                        | 3.3.7   | Apache-2.0 |
| [NUnit](https://www.nuget.org/packages/NUnit)                                                                              | 4.6.1   | MIT        |
| [NUnit.Analyzers](https://www.nuget.org/packages/NUnit.Analyzers)                                                          | 4.15.0  | MIT        |
| [NUnit3TestAdapter](https://www.nuget.org/packages/NUnit3TestAdapter)                                                      | 5.2.0   | MIT        |
| [System.Text.Json](https://www.nuget.org/packages/System.Text.Json) (`net462`, `net481` only)                              | 10.0.15 | MIT        |

The tests keep a `net6.0` build: it runs the `netstandard2.0` library on CoreCLR, as applications on .NET 6 and 7 get
it. NUnit 5, NUnit3TestAdapter 6 and Microsoft.NET.Test.Sdk 17.14 and later have no build for it, so the tests stay on
the newest versions that do (Dependabot skips the others).

## Lock files

The library, the Tools and the tests have a `packages.lock.json` (`RestorePackagesWithLockFile` in
`Directory.Build.props`); CI restores with `--locked-mode`. A change of a package reference therefore comes with the
changed lock files: run `dotnet restore` and commit them. The tests have the same target frameworks on every platform,
so their lock file is the same everywhere. The samples, the benchmarks and the isolate host of the tests have none
(see their project files). A restore for one runtime (`dotnet publish -r`, as `publish.csx` does) writes its lock file under
`artifacts/lock/` instead, so the committed ones stay as they are.

## Samples

The samples reference Avalonia, ScottPlot and CsvHelper (see their project files); they are not part of the package.
The UI samples use only the free packages of Avalonia 12: `Avalonia.Controls.TreeDataGrid` needs a commercial license
from version 11.2 on (its build fails with AVLIC0001 without one), and its free version 11.0.10, built for Avalonia 11,
fails on Avalonia 12 at start with MissingMethodException, so the tables of the samples are `DataGrid`s.
`Avalonia.Diagnostics` has no version for Avalonia 12.
