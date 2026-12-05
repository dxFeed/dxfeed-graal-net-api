* **\[MDAPI-722]\[.NET]** `CandleSymbol` normalizes the session attribute `tho` as in Java: any value other than
  `true` in any case means the default session and is removed from the symbol, so `IBM{tho=false}` and `IBM` are the
  same candle symbol. Before, `IBM{tho=false}` kept the attribute, and `IBM{tho=foo}` threw `FormatException`.
