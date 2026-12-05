* **\[MDAPI-722]\[.NET]** `CandleSymbol` removes the default value of every attribute from the normalized symbol, as
  the C++ API does: `IBM{=t}`, `IBM{a=m}`, `IBM{price=last}`, `IBM{pl=NaN}` and `IBM{tho=false}` are now the same
  candle symbol as `IBM`. The session attribute `tho` is read as in Java: any value other than `true` in any case
  means the default session. Before, these symbols kept the default value, and `IBM{tho=foo}` threw `FormatException`.
