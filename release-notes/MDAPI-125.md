* **\[MDAPI-125]\[.NET]** `TimeSeriesTxModel<TE>.Builder.WithListener` takes the new `TimeSeriesTxModelListener<TE>`,
  which receives the events and the snapshot flag without an `IndexedEventSource`: time series events have no
  sources. The overload with `TxModelListener<TE>` still works, is marked obsolete and will be removed in the next
  major version.
