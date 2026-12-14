* **\[MDAPI-792]\[.NET]** A shared `EventQueue` serves several subscriptions on one polling thread.
    * `EventQueue.CreateShared()` creates a queue with no subscription; `Attach(subscription, tag)` attaches
      subscriptions to it, and `PollTagged` returns each event with the tag of its subscription (`TaggedEvent`).
      `Poll` returns the events of all the subscriptions without their tags.
    * A subscription leaves a shared queue only by being closed; the queue stays open then. As for a bound queue,
      attach a subscription before its symbols are added if it is attached to a feed.
