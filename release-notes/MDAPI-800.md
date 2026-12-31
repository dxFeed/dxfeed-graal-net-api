* **\[MDAPI-800]\[.NET]** **\[BREAKING]** Types that were public only by an oversight are internal now:
    * The interop types `StringNative`, `Utf8StringMarshaler`, `IndexedEventSourceNative`,
      `IndexedEventSourceTypeNative`, `EventCodeNative` and `EventCodeAttribute`. They have no replacement: an
      application works with the event types, which `DXEndpoint.GetEventTypes()` lists.
    * `SymbolParser`: use `CmdArgsUtil.ParseSymbols()`.
    * `ConcurrentSet<T>`, `AttributeUtil`, `EnumUtil`, `BitUtil` and `PlatformUtils`: use `ConcurrentDictionary`,
      `Attribute.GetCustomAttribute()`, `Enum`, the bit operators, `RuntimeInformation` and `Environment` of .NET.
    * `TimeNanosUtil`: use the properties `Time`, `TimeNanos` and `TimeNanoPart` of the events.
    * `AbstractTxModel<TE>.ProcessEvents()`: publish the events through an endpoint with the role `LocalHub`. With an
      `InPlaceExecutor` (`DXEndpoint.Builder.WithExecutor()`) the model gets them inside `ProcessAllPendingTasks()`.
    * The constructor of `GraalException`: only the library throws it; `GraalException.ErrorCode` stays.
    * The section "From v3 to v4" of the README lists all the removals of this version with their replacements.
