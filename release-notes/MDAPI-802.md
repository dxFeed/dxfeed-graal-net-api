* **\[MDAPI-802]\[.NET]** `DXFeedSubscription.GetSymbols` called while another thread adds, removes, sets or clears
  the symbols of the same subscription no longer crashes the process: these calls on one subscription now run one at
  a time.
