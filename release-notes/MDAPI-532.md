* **\[MDAPI-532]\[.NET]** Added `RuntimeStatistics.Get()`: the runtime statistics of the Graal isolate that runs the
  API and of its process.
    * The heap (used, committed, max, and the eden, survivor and old pools), the young and full GC counts and times,
      the threads (live, peak, daemon, started), the CPU time of the process, the uptime, the allocated bytes and the
      available processors.
    * A value is `-1` when the platform or the garbage collector does not give it: the pool and GC values with a native
      package built with the G1 GC, the allocated bytes with GraalVM 25.5.
    * The values are read one by one, not as an atomic snapshot; the counts and times are cumulative since the isolate
      started.
    * A native library older than Graal Native SDK 3.17.0 gives a `NotSupportedException`.
