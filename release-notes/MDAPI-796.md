* **\[MDAPI-796]\[.NET]** The strings of the events are decoded from the native UTF-8 with one allocation instead
  of two and without a call into the runtime for every byte, so receiving events allocates less and takes less time:
  mapping a `TimeAndSale` with its four strings takes about a quarter less time on .NET 8 (296 ns instead of 388 ns,
  272 bytes allocated instead of 400) and less than a third on .NET Framework 4.6.2 (207 ns instead of 697 ns,
  289 bytes instead of 417). Strings sent to the native code are encoded straight into the native memory, without
  an intermediate array.
