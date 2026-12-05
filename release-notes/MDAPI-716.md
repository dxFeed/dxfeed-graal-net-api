* **\[MDAPI-716]\[.NET]** Added `CandleDataType`, the candle symbol attribute `dt` that selects the data used to build
  the candles: `Source`, `Tho`, `All`, `Rth`, `Eth` or any other value, the default `Undefined` leaving the choice to
  the chart server. `CandleSymbol.DataType` returns it, and the normalized candle symbol drops the default value, as
  in Java: `AAPL{=d,dt=}` becomes `AAPL{=d}`.
