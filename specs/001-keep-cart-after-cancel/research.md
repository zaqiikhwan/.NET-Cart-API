# Research: Keep Cart After Cancel & Abandoned-Cart Reminders

The Technical Context had no NEEDS CLARIFICATION items, because the stack is fixed by the existing code and by the input ".NET 10 minimal API, in-memory repository, xUnit, TimeProvider". The decisions below settle the design choices that are left.

## R1. Where does the "is due" rule live?

- **Decision**: In a static `ReminderPolicy` class in `src/CartApi/Domain`. It holds named constants (`FirstReminderAfter = 24h`, `SecondReminderAfter = 72h`, `ReminderWindow = 30 days`, `MaxReminders = 2`) and a pure `IsDue(Cart cart, DateTimeOffset now)` method. `Cart.RecordReminder(now)` calls it and throws `InvalidOperationException` when the cart is not due.
- **Rationale**: A pure function of (cart, now) is easy to test at exact boundaries with `FixedClock`. It meets constitution rules 2 and 3 and FR-013.
- **Alternatives considered**: Putting the logic in `CartService` was rejected because rules belong in the domain. Configurable `IOptions` was rejected because the spec says the thresholds are fixed and configuration adds infrastructure.

## R2. Boundary semantics

- **Decision**: Due when `now >= cancelledAt + step` and `now < cancelledAt + 30 days`. The step is 24 h when `RemindersSent == 0` and 72 h when it is 1.
- **Rationale**: Matches the spec edge case "due at exactly 24 h / 72 h, ineligible at exactly 30 days".
- **Alternatives considered**: A step measured from `LastReminderAt` (for example 48 h after the first reminder) was rejected because the spec measures both steps from the cancel time, which keeps the schedule predictable even when marketing sends late.

## R3. What counts as "the shopper returned"

- **Decision**: `AddItem`, a `RemoveItem` that actually removed something, and `StartCheckout` call a private `ResetReminderCycle()` that clears `CheckoutCancelledAt`, `RemindersSent` and `LastReminderAt`. Viewing the cart (`GET`) and changing consent do **not** reset.
- **Rationale**: FR-011 lists exactly these three actions. A no-op remove does not change the cart, which matches the existing behaviour where `UpdatedAt` is not touched in that case.
- **Alternatives considered**: Resetting on any read was rejected because the marketing tool might read the cart and accidentally cancel reminders.

## R4. Listing due carts from the repository

- **Decision**: Add `IReadOnlyCollection<Cart> GetAll()` to `ICartRepository`. The in-memory implementation returns a snapshot taken under the lock. `CartService.ListDueReminders()` filters with `ReminderPolicy.IsDue`.
- **Rationale**: This is the smallest change. Filtering stays in the domain and the repository stays dumb.
- **Alternatives considered**: `GetDueReminders(now)` on the repository was rejected because it would leak domain rules into persistence.

## R5. Idempotency of "record reminder"

- **Decision**: No idempotency key. Recording is accepted only while the cart is due, so an immediate retry after success sees "not due" (409) and changes nothing.
- **Rationale**: The due rule already prevents double counting (spec edge case "retry by the marketing tool") without adding state.
- **Alternatives considered**: An idempotency key per reminder was rejected because it adds state and API surface for no benefit at this scale.

## R6. Route for the due list

- **Decision**: `GET /carts/reminders/due` maps outside the existing `/carts/{userId}` group. ASP.NET Core routing ranks literal segments above parameters, and the existing group has no `GET /carts/{userId}/due` route, so there is no conflict. The user id `reminders` still resolves correctly for `GET /carts/reminders`.
- **Rationale**: Keeps the URL agreed in the grill-me session.
- **Alternatives considered**: `/reminders/due` at the root would also work, but it was rejected to keep the URL agreed with the user.

## R7. Consent during checkout

- **Decision**: Consent can be changed in any cart status. `SetReminderConsent` does not call `EnsureActive`.
- **Rationale**: Consent is personal data about the shopper, not cart content. Blocking a withdrawal would be wrong.

## R8. Test approach

- **Decision**: Service-level xUnit tests that reuse the existing `FixedClock` pattern. Add a way to advance the clock (a mutable `Now` property, or a new `MutableClock` in the tests) to cross the 24 h, 72 h and 30-day boundaries. No HTTP tests are needed, so `WebApplicationFactory` is not added, consistent with rule 4. Endpoint behaviour is checked manually through `CartApi.http` (see quickstart).
- **Rationale**: Matches the existing test style and adds no packages.
