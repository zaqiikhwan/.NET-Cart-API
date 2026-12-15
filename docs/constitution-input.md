# Input for /speckit-constitution

Paste the text below after `/speckit-constitution` during the demo.

---

This is a .NET 10 minimal API (Cart API) with an xUnit test project.

- Every behaviour change starts with a failing test in tests/CartApi.Tests.
- Domain rules live in src/CartApi/Domain, not in endpoint handlers.
- Use TimeProvider for anything time-based, never DateTime.Now, so tests can control time.
- Keep it simple: no new NuGet packages or infrastructure unless the spec asks for it.
- Personal data (for example marketing consent) must be explicit in the data model and never assumed.
- Each task must be small enough to review in one short pull request.
