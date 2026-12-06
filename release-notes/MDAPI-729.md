* **\[MDAPI-729]\[.NET]** `InstrumentProfileWriter` (namespace `DxFeed.Graal.Net.Ipf`) writes instrument profiles to a
  file (`WriteToFile`) or a stream (`Write`) in the Instrument Profile Format, as the Java writer does: a header of the
  used fields, the custom fields included, for each type of the profiles, CSV quoting of values with commas, quotes and
  line breaks, and the `##COMPLETE` tag at the end. A name that ends with `.gz` gives gzip data, one that ends with
  `.zip` gives a zip archive with one entry. `InstrumentProfileReader` reads the output back.
