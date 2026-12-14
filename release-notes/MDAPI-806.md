* **\[MDAPI-806]\[.NET]** `Underlying.Expiration` is marked obsolete and will be removed in the next major version.
  The underlying has no expiration of its own, so neither the native event nor the Java API carries it: the property
  was always 0 in a received event and was not published. The expiration of an option series is `Series.Expiration`.
