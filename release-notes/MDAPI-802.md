* **\[MDAPI-802]\[.NET]** `DXFeedSubscription.GetSymbols` called while another thread adds, removes, sets or clears
  the symbols of the same subscription no longer crashes the process. These calls on one subscription now run one at
  a time, together with `Close`, the aggregation period and events batch limit setters and adding or removing a change
  handler, so that a change handler may read or change the symbols while another thread changes them.
