* **\[MDAPI-718]\[.NET]** `DXPublisher.GetSubscription(Type)` returns the subscription of the publisher to an event type:
  the symbols that the clients of the endpoint subscribe to. A publisher can now publish only what is asked for.
  * `DXPublisherSubscription` implements `IObservableSubscription` and raises `SymbolsAdded`, `SymbolsRemoved` and
    `SubscriptionClosed`. Each added handler first receives the symbols already subscribed.
  * The subscription closes with its endpoint; `GetSubscription` returns one instance per event type.
  * New sample `PublishProfilesSample` publishes a profile for every subscribed `*:TEST` symbol.
