* **\[MDAPI-824]\[.NET]** The API is built on Graal Native SDK 3.21.0 with QDS 3.360.
    * New order sources `OrderSource.TSX`, `tsx`, `TSXV` and `tsxv` of the Toronto Stock Exchange and the TSX Venture
      Exchange. `Order` events are publishable on all four; `TSX` and `TSXV` have a full order book.
    * **Behavior change:** endpoints with the roles `StreamFeed`, `StreamPublisher` and `LocalHub` now take the
      defaults of their properties from the system properties (`SystemProperty`), as the other roles do; before, they
      ignored them. A property set in the builder takes precedence, so set there a property that must not follow the
      system one, for example `WithProperty(DXEndpoint.DXEndpointEventTimeProperty, "false")`.
    * `TapeWriter.Open` writes compressed (`.gz`, `.zip`) and split tapes and takes more options of QD.
      `TapeRecord.All` includes the records `Message` and `Configuration` with a field of the new type
      `TapeSerialType.SerialObject`, so the numbers of the records after them changed. A text or csv tape rejects these
      two records with a `TapeException`: a loop over `TapeRecord.All` that writes such a tape must leave them out.
    * `HistoryEndpoint` passes symbols with `&`, `#` or spaces correctly.
    * **Deprecated:** macOS x64 (`osx-x64`). Graal Native SDK 3.22.0 removes its library, so a later version of the
      API, on that SDK, will have neither the library nor the tools and samples for `osx-x64`. This version supports
      it as before.
