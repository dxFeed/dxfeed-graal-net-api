# Benchmarks

[BenchmarkDotNet](https://benchmarkdotnet.org/) benchmarks of the library. The project is not part of the solution;
CI builds it on every platform, so it keeps compiling, but does not run it: numbers from shared runners are too noisy
to compare. Run it in Release from the repository root, with a target framework (`net8.0`, `net10.0`, or `net462` for
the `netstandard2.0` build of the library on the .NET Framework); the BenchmarkDotNet options follow `--`:

```sh
dotnet run -c Release -f net8.0 --project tests/DxFeed.Graal.Net.Benchmarks -- --inProcess --filter '*'
dotnet run -c Release -f net8.0 --project tests/DxFeed.Graal.Net.Benchmarks -- --inProcess --job short --filter '*Snapshot*'
dotnet run -c Release -f net8.0 --project tests/DxFeed.Graal.Net.Benchmarks -- --inProcess --job dry --filter '*'
```

The last line runs every benchmark once, to check that they all work.

`--inProcess` is needed: the project that BenchmarkDotNet generates for a separate process would inherit the target
frameworks of `Directory.Build.props` of the repository and fail to restore.

- `IndexedEventModelSnapshotBenchmark`: a complete snapshot of 1 000, 10 000 and 100 000 orders in one batch, with
  the indexes in increasing, decreasing (the order of a time series from the feed) and random order.
- `IndexedEventModelSizeLimitBenchmark`: a snapshot far larger than the size limit of the model.
- `IndexedEventModelUpdateBenchmark`: single updates (insert and remove, replace) at the front, in the middle and at
  the end of a model of 10 000 orders, with and without an `EventsChanged` handler.
- `TxEventProcessorSnapshotBenchmark`: a snapshot through the transaction processor of the transaction models.
- `EventMapperFromNativeBenchmark`: a batch of 1 000 native events mapped to managed ones, as a subscription receives
  them (`Quote`, `TimeAndSale`, `Order`, `Candle`, `Greeks`); time and allocations per event.
- `EventMapperToNativeBenchmark`: a batch of 1 000 managed events mapped to native ones and released, as a publisher
  sends them.
- `CandleSymbolsFromNativeBenchmark`: a batch of 10 000 native candles whose symbols take turns (1, 100 and 10 000
  symbols, the last more than the library keeps parsed), as a subscription to several candle symbols receives them.
- `Utf8DecodeBenchmark`, `Utf8EncodeBenchmark`: a string of 4, 16, 64 and 1 000 UTF-8 bytes, ASCII or multibyte,
  decoded from native memory or encoded into it.

The models are fed directly, without a feed or a network, through the internal `ProcessEvents` seam; the mappers and
the strings are measured on native memory the benchmark creates, without the native library.

## Comparing two commits

BenchmarkDotNet runs in process here, so one run measures one build of the library. To compare a change with its
base, run the same benchmarks twice on the same machine: once against the library of a worktree of the base commit,
given with `-p:DxFeedLibraryProject` (a relative path is taken from the directory the command runs in), and once
against the library of this checkout. Each run writes its tables into the folder of its own `--artifacts`:

```sh
git worktree add ../baseline origin/main
dotnet run -c Release -f net8.0 --project tests/DxFeed.Graal.Net.Benchmarks \
  -p:DxFeedLibraryProject=../baseline/src/DxFeed.Graal.Net/DxFeed.Graal.Net.csproj \
  -- --inProcess --filter '*Mapper*' --artifacts ../bench-baseline
dotnet run -c Release -f net8.0 --project tests/DxFeed.Graal.Net.Benchmarks \
  -- --inProcess --filter '*Mapper*' --artifacts ../bench-change
git worktree remove ../baseline
```

The baseline must have the internals the benchmarks use and let this assembly see them (`InternalsVisibleTo` of
`DxFeed.Graal.Net.Benchmarks`, an unsigned build); a released package, signed, does not.

## Where the numbers go

The full tables of both runs, with the BenchmarkDotNet line that names the processor, the operating system and the
runtime, go into the description of the pull request. The release note states only what does not depend on the
machine: the work no longer done (allocations, copies, calls per event), the complexity, or a ratio measured on the
same machine (see `release-notes/README.md`).
