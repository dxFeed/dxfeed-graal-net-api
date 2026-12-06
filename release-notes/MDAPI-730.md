* **\[MDAPI-730]\[.NET]** `TapeWriter` (namespace `DxFeed.Graal.Net.Tape`) writes QD tapes, binary or text, from
  records and fields of the QD scheme, without an endpoint: the tape writer of the Graal Native SDK 3.20.0, whose
  functions are experimental. The tape has the bytes that QD writes for the same records and reads back as any tape.
  * `TapeRecord` and `TapeField` list the records and fields of the scheme with their `TapeSerialType`; a record
    is written by calls (`BeginRecord`, the setters, `EndRecord`, or `WriteRecord`) or in a batch (`WriteBatch`).
  * Errors are `TapeException` with a `TapeErrorCode`, an unknown record or field included; `Close` reports the last
    error of the file.
  * New sample `TapeWriterSample` writes quotes to a tape that `ConvertTapeFileSample` reads.
