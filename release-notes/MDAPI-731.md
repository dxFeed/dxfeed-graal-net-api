* **\[MDAPI-731]\[.NET]** Added the `Diagnose` tool: it checks the way to the data of an address step by step (DNS, a
  TCP connect to each IP address, the states and connection errors of the endpoint, the first events of each type) and
  prints a verdict (`DATA`, `PARTIAL DATA`, `CONNECTED, NO DATA`, `CANNOT CONNECT`, `CANNOT RESOLVE`) with a hint, as
  the Diagnose tools of the C++, Go and Rust APIs do. The verdict is the exit code; `--compare` checks a second address,
  `--report` writes the output to a file. Logins, user names, passwords and tokens are hidden in the output and the
  report.
