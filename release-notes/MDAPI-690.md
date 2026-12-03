* **\[MDAPI-690]\[.NET]** Migrated to the Graal Native SDK 3.20.0
  (changes since 3.19.0: https://github.com/dxFeed/dxfeed-graal-native-sdk/blob/main/ReleaseNotes.md).
    * QDS 3.359 and its default trading schedules: US equities trade 23/5 from Sunday 2026-12-06 21:00 ET, which opens
      the trade date 2026-12-07. The trading day of `NewYorkETH`, `XNAS`, `EquityUS`, `ARCX` and the other US equity
      venues, and the day of `OPRA` and `OPRA15`, end at 20:15 ET instead of midnight; the pre-market session of
      `NewYorkETH`, `XNAS`, `EquityUS` and `ARCX` starts at 21:00 ET of the previous day. The default schedules apply to
      every date, so with this version a trading day before 2026-12-07 ends at 20:15 ET too, and an older version gives
      the old days and sessions after 2026-12-06 21:00 ET. New schedules: `XMOD`, `NEON`, `XCNQ`, `Gettex`,
      `Gettex_CERT`, `OPRA_GTH_EQ`, `OPRA15_GTH_IDX` and `OPRA15_GTH_ETF`; `XTSE` is in the time zone `Canada/Eastern`
      and has an after-market session from 16:15 to 17:00.
    * The native libraries are built with GraalVM 25.6: GraalVM Community 25.6.5.1, and Oracle GraalVM 25.6.5.1 for
      `DxFeed.Graal.Native.Oracle` and `DxFeed.Graal.Native.Oracle.G1`; macOS x64 stays on GraalVM Community for
      JDK 25.0.1.
    * `BuildInfo.Gc` gives `G1 GC` with `DxFeed.Graal.Native.Oracle.G1` instead of `null`.
    * A dxlink endpoint no longer prints `SLF4J: Failed to load class "org.slf4j.impl.StaticLoggerBinder"` and two more
      lines to stderr.
    * An address with `[login=callback:<password>]`, a basic login of a user named `callback`, now selects a login
      handler of the native library with that name and fails to connect, since there is none: give such a user with
      `user=` and `password=` instead.
    * Documented: with `DxFeed.Graal.Native.Oracle.G1`, a wrong value of a heap or GC option of `IsolateArguments`
      (`-Xmx64q`, also `-XX:MaxHeapSize`, `-XX:ParallelGCThreads` and the others listed there) ends the process with the
      exit code 1 instead of throwing; the Qds `connect` tool with a tape and the stream or history contract drops the
      records that the tape cannot write in time; `DXPublisher.PublishEvents` drops the events of a closed endpoint
      silently.
    * README: the NuGet badge shows the latest stable version of `DxFeed.Graal.Net` on nuget.org instead of a version
      written by the release script, and a new badge shows the version of the Graal Native SDK that the package depends
      on; a test of the release scripts checks that this badge matches the `DxFeed.Graal.Native` version of the
      project.
