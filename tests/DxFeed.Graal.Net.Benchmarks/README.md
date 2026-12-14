# Benchmarks

[BenchmarkDotNet](https://benchmarkdotnet.org/) benchmarks of the library. The project is not part of the solution, and
CI does not build or run it. Run it in Release from the repository root; the BenchmarkDotNet options follow `--`:

```sh
dotnet run -c Release --project tests/DxFeed.Graal.Net.Benchmarks -- --inProcess --filter '*'
dotnet run -c Release --project tests/DxFeed.Graal.Net.Benchmarks -- --inProcess --job short --filter '*Snapshot*'
```

`--inProcess` is needed: the project that BenchmarkDotNet generates for a separate process would inherit the target
frameworks of `Directory.Build.props` of the repository and fail to restore.

- `IndexedEventModelSnapshotBenchmark`: a complete snapshot of 1 000, 10 000 and 100 000 orders in one batch, with
  the indexes in increasing, decreasing (the order of a time series from the feed) and random order.
- `IndexedEventModelSizeLimitBenchmark`: a snapshot far larger than the size limit of the model.
- `IndexedEventModelUpdateBenchmark`: single updates (insert and remove, replace) at the front, in the middle and at
  the end of a model of 10 000 orders, with and without an `EventsChanged` handler.
- `TxEventProcessorSnapshotBenchmark`: a snapshot through the transaction processor of the transaction models.

The models are fed directly, without a feed or a network, through the internal `ProcessEvents` seam.
