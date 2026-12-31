* **\[MDAPI-858]\[.NET]** **\[BREAKING]** Migrated to Graal Native SDK 4.0.0:
    * `DXEndpoint.Executor()`, deprecated before, is removed: the SDK sets an executor only before an endpoint is built.
      Use `DXEndpoint.Builder.WithExecutor()`.
    * Intel Macs are no longer supported: the SDK has no library for macOS x64, so the package, the tools and the samples
      have none either. An application for them stays on v3.4.0. On Apple silicon use the Arm64 version of .NET: an x64
      process under Rosetta 2 does not work either.
    * The tool `NetTest` has no option `--legacy`: it published through a function that the SDK removed.
    * A native library of the SDK 3.x cannot be used with this version.
