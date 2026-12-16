* **\[MDAPI-812]\[.NET]** `CandleSymbol` of a `null` symbol no longer throws `NullReferenceException` from `Equals`
  and `GetHashCode`, so it can be compared and put into a set or a dictionary; two such symbols are equal.
  `Candle.EventSymbol` of a `null` candle symbol is now `null`, as for the other events, instead of the string
  `"null"` (which a published candle sent as the symbol `"null"`).
