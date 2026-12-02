* **\[MDAPI-231]\[.NET]** Added the unitary order sources `OrderSource.COMPOSITE`, `REGIONAL` and `AGGREGATE` of the
  Java and C++ APIs, which represent both sides of a book; a subscription without a source uses them instead of the
  `_BID` / `_ASK` pairs when the system property `dxscheme.unitaryOrderSource` is `true`.
    * Fixed: `OrderSource.IsSpecialSourceId` accepts the ids 1–9 as in Java, so `OrderBase.EventSource` reads the
      source of an order from these sources instead of throwing `ArgumentException`.
    * Added the built-in sources `dex`, `bzx`, `ocea`, `IGC` / `igc`, `EDX` / `edx`, `NUAM` / `nuam`, `MOON` / `moon`,
      `OTCM` / `otcm`, `BOSS` / `boss` and `NEO` / `neo`; `NUAM` has a full order book.
