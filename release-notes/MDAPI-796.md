* **\[MDAPI-796]\[.NET]** The strings of the events are decoded from the native UTF-8 with one allocation instead
  of two and without a call into the runtime for every byte, so receiving events allocates less and takes less time:
  mapping a `TimeAndSale` with its four strings allocates about a third less memory and runs about 1.3 times faster
  on .NET 8 and about 3 times faster on .NET Framework. Strings sent to the native code are encoded straight into
  the native memory, without an intermediate array.
