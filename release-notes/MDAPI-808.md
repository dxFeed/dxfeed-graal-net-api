* **\[MDAPI-808]\[.NET]** A received `Candle` no longer parses its candle symbol again for every event: the symbols
  of received candles are parsed once and shared by the events of each symbol. Receiving a candle allocates
  144 bytes instead of about 1 KB and runs about 20 times faster on .NET 8 and on .NET Framework; with more
  candle symbols than the library keeps parsed (4 096), the symbols beyond them are parsed as before.
