* **\[MDAPI-102]\[.NET]** Added the events `SymbolsAdded`, `SymbolsRemoved`, `SubscriptionClosed` and
  `ConfigurationChanged` to `DXFeedSubscription`, as `ObservableSubscriptionChangeListener` of the Java API, and made
  `Close()` the end of life of a subscription, as in the C++ API.
    * A new `SymbolsAdded` handler first receives the symbols that the subscription already has. The handlers run
      synchronously on the thread that changes the subscription.
    * `Close()` raises `SubscriptionClosed` once and removes all handlers; a closed subscription is released by its
      feed. `Close()` is thread-safe, and calling it again does nothing.
    * Behaviour change: `Dispose()` now closes the subscription through `Close()`, so it raises `SubscriptionClosed`,
      and then releases the native resources. Before, it already closed the subscription natively, without events.
    * The listeners and handlers are not called after `Close()` returns: it waits for their calls in progress on other
      threads, and the events that arrive later are dropped. Called on a thread inside a listener or a handler of any
      subscription, it does not wait, so those calls may still end after it returns.
    * On a closed subscription, adding an event listener or a handler does nothing and does not throw.
