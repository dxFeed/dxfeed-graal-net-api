* **\[MDAPI-761]\[.NET]** A listener that throws or an event that cannot be mapped no longer loses a batch of events
  for the other listeners, and a `TxModelListener` that throws no longer breaks the transactions of `IndexedTxModel`
  and `TimeSeriesTxModel`.
  * `DXFeedSubscription` delivers each batch to every listener even when one of them throws; the exception is
    written to `Console.Error` by its type and stack frames, without its message.
  * An event that the library cannot map, such as an event type of a newer native SDK, is skipped and the other
    events of its batch are delivered; the first such event of each event code and exception type is written to
    `Console.Error`.
  * When a `TxModelListener` throws, the next transaction of that source holds only its own events and is not
    taken for a snapshot, and the other events and sources of the batch are still delivered.
