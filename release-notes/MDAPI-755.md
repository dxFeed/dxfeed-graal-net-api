* **\[MDAPI-755]\[.NET]** **\[BREAKING]** Removed the members that were marked obsolete before:
    * `DXFeed.GetLasEventIfSubscribed`, the misspelled name: use `DXFeed.GetLastEventIfSubscribed`.
    * `TimeSeriesTxModel<TE>.Builder.WithListener(TxModelListener<TE>)`: use the overload with
      `TimeSeriesTxModelListener<TE>`, whose listener has no source parameter. `WithListener(TxModelListener<TE>)` moved
      from the common base `AbstractTxModel<TE>.Builder<TB, TM>` to `IndexedTxModel<TE>.Builder`: code that builds an
      `IndexedTxModel<TE>` does not change, but has to be compiled again.
    * `Underlying.Expiration`, which the library never set or published: use `Series.Expiration` for the expiration of
      an option series.
