* **\[MDAPI-751]\[.NET]** `OtcMarketsOrder.ToString()` prints the flags of the order (`open`, `unsolicited`,
  `saturated`, `autoEx` and `NMS`) as `True` or `False`. Before, it printed the same bit-mask constants for every
  order: `open=1, unsolicited=2, saturated=16, autoEx=32, NMS=64`.
