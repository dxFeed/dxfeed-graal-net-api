* **\[MDAPI-706]\[.NET]** `JavaException` hides credentials in its message and Java stack trace: the user info of a URL
  (`http://****@host`) and the values of the `user`, `password`, `login` and `token` properties. Before, a failed read
  of instrument profiles from `http://user:password@host/...` showed the password.
