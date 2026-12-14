* **\[MDAPI-792]\[.NET]** A shared `EventQueue` serves several subscriptions on one polling thread.
    * `EventQueue.CreateShared()` creates a queue with no subscription; `Attach(subscription, tag)` attaches
      subscriptions to it, and `PollTagged` returns each event with the tag of its subscription (`TaggedEvent`).
      `Poll` returns the events of all the subscriptions without their tags.
    * A subscription leaves a shared queue only by being closed; the queue stays open then. As for a bound queue,
      attach a subscription before its symbols are added if it is attached to a feed.
    * Experimental (`DXFEED0001`): `EventQueue.SetReadySignal(EventWaitHandle)` on Windows and
      `SetReadySignal(int fileDescriptor)` on Linux and macOS give the queue an OS object that the native library
      makes ready whenever the queue has work, so an event loop of the host (a UI toolkit, a game engine) waits for it
      with its other sources and polls with a zero timeout; `ClearReadySignal()` removes it. The object stays owned
      by the caller; the queue keeps the handle of a Windows event open until it no longer writes to it.
