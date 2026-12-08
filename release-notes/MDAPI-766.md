* **\[MDAPI-766]\[.NET]** Credentials are masked in more error texts, and a string with a NUL character is rejected
  before it reaches the native code.
    * One masker hides credentials in the message, class name and Java stack trace of `JavaException`, in the
      messages of `TapeException` that come from the native code, and in the output of the Tools. It also masks keys
      that end with `password`, `token`, `secret` or `apikey` (`keyStorePassword=`, `access_token=`), `username=`,
      `auth=` and `authorization=`, a key at the start of the text, a password with `,` or `)` inside a property
      block, and `user:password@host` without a scheme or with `/` in the password.
    * A string with a NUL character passed to the native code (an address, a symbol, a token, a system property)
      throws `ArgumentException`. Before, the native code used only the part before the NUL.
