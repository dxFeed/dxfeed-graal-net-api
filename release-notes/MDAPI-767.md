* **\[MDAPI-767]\[.NET]** `AuthToken.ToString()` returns the scheme and a mask, such as `Basic ****`, instead of the
  credential, so a token written to a log, a message or an exception text no longer leaks; the debugger shows the
  same text and does not expand `Value`, `Password`, `HttpAuthorization` or the native handle.
    * This deliberately differs from the Java API, whose `AuthToken.toString()` returns the credential. Use
      `HttpAuthorization` for the value of the HTTP `Authorization` header, or `Scheme` and `Value`.
