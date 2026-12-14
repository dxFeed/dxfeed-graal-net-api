* **\[MDAPI-806]\[.NET]** `Underlying.Expiration` is marked obsolete and will be removed in the next major version.
  The underlying has no expiration of its own, so neither the native event nor the Java API carries it: the library
  never set the property and did not publish it. The expiration of an option series is `Series.Expiration`.
