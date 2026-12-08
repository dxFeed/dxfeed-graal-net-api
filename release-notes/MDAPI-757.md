* **\[MDAPI-757]\[.NET]** On macOS the thread exit callback that detaches native threads declares the pthread TLS
  key with its real size (`pthread_key_t` is 8 bytes there, not 4), so registering the key no longer writes past
  a 4-byte variable.
