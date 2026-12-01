* **\[MDAPI-102]\[.NET]** Added the events `SymbolsAdded`, `SymbolsRemoved`, `SubscriptionClosed` and
  `ConfigurationChanged` to `DXFeedSubscription`, as `ObservableSubscriptionChangeListener` of the Java API, and made
  `Close()` the end of life of a subscription, as in the C++ API.
    * A new `SymbolsAdded` handler first receives the symbols that the subscription already has. The handlers run
      synchronously on the thread that changes the subscription.
    * `Close()` raises `SubscriptionClosed` once and removes all handlers; a closed subscription is released by its
      feed. `Close()` is thread-safe, and calling it again does nothing. `Dispose()` closes the subscription in the
      same way and then releases its native resources.
    * The listeners and handlers are not called after `Close()` returns: it waits for their calls in progress on other
      threads (called from a listener or a handler, it does not wait), and the events that arrive later are dropped.
    * On a closed subscription, adding an event listener or a handler does nothing and does not throw.
