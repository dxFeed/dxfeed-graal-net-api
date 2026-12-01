* **\[MDAPI-101]\[.NET]** Added the public constructors of `DXFeedSubscription` and attaching a subscription to
  feeds: `DXFeed.AttachSubscription`, `DXFeed.DetachSubscription`, `DXFeed.DetachSubscriptionAndClear`,
  `DXFeedSubscription.Attach` and `DXFeedSubscription.Detach`, as in the Java and C++ APIs.
    * A constructed subscription receives no events until it is attached to a feed; it may be attached to several
      feeds. Attaching it twice, attaching a closed one or detaching one that is not attached does nothing.
    * A feed keeps an attached subscription alive until it is detached or closed or the endpoint closes; `Close()`
      detaches a subscription from every feed. The feed of a closed endpoint holds no subscription.
    * `Attach`, `Detach` and `Close()` are thread-safe: concurrent calls never leave a feed holding a subscription
      that is not attached, also when they are called from listeners and handlers.
    * `DetachSubscriptionAndClear` keeps the symbols of the subscription; with a local hub endpoint its listeners
      receive no empty events.
    * `DXFeedSubscription` is no longer sealed, so a class may derive from it; it has no virtual members to override.
