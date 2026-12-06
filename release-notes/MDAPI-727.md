* **\[MDAPI-727]\[.NET]** The `Message` event (namespace `DxFeed.Graal.Net.Events.Misc`): a message with an
  application-specific attachment that is neither lasting nor indexed, so the messages are never conflated. The
  attachment is a string: an attachment of another type published from Java is received as its string representation.
  It can be subscribed to and published like the other events.
