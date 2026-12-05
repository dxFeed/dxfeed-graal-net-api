* **\[MDAPI-717]\[.NET]** `MarketEventSymbols` got the members of the Java class it lacked: `BuildSpreadSymbol`, which
  builds the canonical spread symbol (`=2*A+B-C`) from the ratios of the legs, `GetExchangesByPattern`, which returns
  the exchange codes matching a character class, and the constants `ExchangesPattern`, `SupportedExchanges` and
  `DefaultExchanges`.
