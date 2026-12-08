* **\[MDAPI-765]\[.NET]** `IndexedEventModel`, `TimeSeriesEventModel` and `MarketDepthModel` call their handlers
  after the lock of the model is released. A handler may wait for another thread that reads or changes the model
  (`GetEvents()`, `Count`, `GetDepthLimit()`, `SizeLimit`, `SetDepthLimit`) without a deadlock, and a slow handler no
  longer blocks the readers of the model. The handlers of one model are still never called concurrently and see the
  changes in order; changes made while a handler runs are reported together by its next call, and a handler that
  changes the model gets that call after it returns, not inside the change.
  * `MultipleMarketDepthSample`: `MultipleMarketDepthModel` disposes a removed model and calls its own listener outside
    its lock, which the listeners of the models take too; before, `RemoveSymbol` could wait forever for a model whose
    listener waited for that lock.
