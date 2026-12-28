* **\[MDAPI-847]\[.NET]** The exception of `InstrumentProfileReader.ReadFromFile(address, token)` no longer shows the
  token when it has a line break, for example at the end of a token read from a file. The HTTP client of Java rejects
  such a token before it is sent and puts it into the text of the exception, which applications often log. If this
  happened to a token of yours, replace the token.
    * The value of an `Authorization:` or `Proxy-Authorization:` header is now masked too in the exceptions and the log
      messages of the native library and in the output of the Diagnose tool.
