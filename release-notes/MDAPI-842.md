* **\[MDAPI-842]\[.NET]** `TapeWriter` calls the `dxfg_v4_qtp_*` functions of the Graal Native SDK instead of the
  `dxfg_v4_tape_*` ones, which SDK 3.21.0 deprecates. The API and the bytes of the tapes are the same.
    * An application that replaces the native library of the package needs version 3.21.0 or later of it for the tape
      writer. With an older one `TapeWriter.IsAvailable` is `false`, and opening a tape throws a
      `NotSupportedException`.
