* **\[MDAPI-166]\[.NET]** Added the glossary types of the Java and C++ APIs in the `DxFeed.Graal.Net.Glossary`
  namespace: `AdditionalUnderlyings`, `CFI` and `PriceIncrements`, which work with the `AdditionalUnderlyings`, `CFI`
  and `PriceIncrements` texts of `InstrumentProfile`.
    * `AdditionalUnderlyings` parses the text (`Parse`), builds it from symbols and SPCs (`FromMap`) and gives the SPC
      of a symbol (`GetSpc`); the static `GetSpc(text, symbol)` reads the SPC without creating an object.
    * `CFI` parses a CFI code (`Parse`, `FromIntCode`), gives its category, group and type predicates, and deciphers
      the code into `CFI.Value` and `CFI.Attribute` objects (`Decipher`, `Describe`).
    * `PriceIncrements` parses the increments (`Parse`, `FromIncrement`, `FromIncrements`), gives the increment and
      precision of a price, and rounds (`RoundPrice`) and steps (`IncrementPrice`) prices; the new `RoundingMode`
      enum has the values of `java.math.RoundingMode`.
    * The objects are immutable and thread-safe and need no disposal. A `null` or empty input gives `Empty`. Invalid
      input throws `ArgumentException`, and `RoundingMode.Unnecessary` on an inexact price throws
      `ArithmeticException`, with the Java exception as the inner exception.
