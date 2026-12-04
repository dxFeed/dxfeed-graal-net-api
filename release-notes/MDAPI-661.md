* **\[MDAPI-661]\[.NET]** Documented in the README section "Authentication": several endpoints of one `LoginHandler`
  that connect at the same time while it has no current token may leave one of them without data until the QD server
  closes the connection after its authentication timeout; give the handler an initial token, or connect the other
  endpoints after the first one has logged in.
