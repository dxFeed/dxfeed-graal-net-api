* **\[MDAPI-670]\[.NET]** Fixed a crash on thread exit ("Attempt to execute managed code after the .NET runtime
  thread state has been destroyed") of an application built for .NET 8 or earlier that runs on .NET 9 or later.
    * The thread exit callback is now chosen by the runtime, not by the target framework of the application.
