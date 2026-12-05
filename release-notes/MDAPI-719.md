* **\[MDAPI-719]\[.NET]** `ToString()` of the events prints numbers with the invariant culture, as Java does:
  `high52WeekPrice=360.83` and `NaN` on every machine. Before, a culture with a comma decimal separator printed
  `360,83` and a localized NaN. The period and price level attributes of a candle symbol are culture-independent too.
