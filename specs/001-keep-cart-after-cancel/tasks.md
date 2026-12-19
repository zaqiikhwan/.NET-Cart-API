---

description: "Task list for CART-142: Keep Cart After Cancel & Abandoned-Cart Reminders"
---

# Tasks: Keep Cart After Cancel & Abandoned-Cart Reminders

**Input**: Design documents from `specs/001-keep-cart-after-cancel/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: REQUIRED. Constitution principle I (Test-First) requires every behaviour change to start with a failing test. In each story, the test tasks come first and MUST fail (a compile failure counts) before the implementation tasks start.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested on its own.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: The user story this task belongs to (US1, US2, US3)

## Path Conventions

Single project: `src/CartApi/` and `tests/CartApi.Tests/` at the repository root. The domain code is in `src/CartApi/Domain/`.

---

## Phase 1: Setup (Shared Test Infrastructure)

**Purpose**: Give every test a clock that can move forward, for the 24 h, 72 h and 30-day boundaries (research.md R8).

- [X] T001 Create a shared test clock `TestClock : TimeProvider` with a settable start time and `Advance(TimeSpan)`, where `GetUtcNow()` returns the current value, in tests/CartApi.Tests/TestClock.cs
- [X] T002 Replace the private `FixedClock` in tests/CartApi.Tests/CartServiceTests.cs with `TestClock` (same start of 2026-12-15 09:00 UTC) and delete the `FixedClock` class

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Confirm a green baseline before any behaviour changes.

- [X] T003 Run `dotnet test CartDemo.slnx` and confirm all 8 existing test cases pass after T001–T002 (refactor only, no behaviour change)

**Checkpoint**: Baseline green. User story work can start.

---

## Phase 3: User Story 1 - Cart is kept when checkout is cancelled (Priority: P1) 🎯 MVP

**Goal**: Cancelling checkout keeps the cart, returns it to `Active` with the same items and prices, and records the cancel time.

**Independent Test**: Add items, start checkout, cancel, then find the cart. It exists, is `Active`, has the same items and total, can be edited, and `CheckoutCancelledAt` equals the clock time.

### Tests for User Story 1 ⚠️ (write first, must fail)

- [X] T004 [US1] In tests/CartApi.Tests/CartServiceTests.cs, replace `CancelCheckout_currently_deletes_the_cart` with `CancelCheckout_keeps_cart_active_with_same_items`. It asserts that `CancelCheckout` returns true, that `Find` is not null, that `Status == CartStatus.Active`, that the items and `Total` are unchanged, and that `CheckoutCancelledAt == clock now`.
- [X] T005 [US1] Add `CancelCheckout_then_cart_is_editable_again` (after a cancel, `AddItem` succeeds and `RemoveItem` succeeds) in tests/CartApi.Tests/CartServiceTests.cs
- [X] T006 [US1] Add `New_cart_has_no_checkout_cancelled_time` (`CheckoutCancelledAt` is null) in tests/CartApi.Tests/CartServiceTests.cs. Keep `CancelCheckout_without_checkout_does_nothing` unchanged.
- [X] T007 [US1] Run `dotnet test CartDemo.slnx` and confirm that T004–T006 fail because `CheckoutCancelledAt` is missing or the cart is deleted

### Implementation for User Story 1

- [X] T008 [US1] In src/CartApi/Domain/Cart.cs, add `CheckoutCancelledAt` (data-model.md `Cart.CheckoutCancelledAt`) and a `CancelCheckout(DateTimeOffset now)` method that follows the data-model.md `CancelCheckout` transition. For US1 it only sets `Status`, `CheckoutCancelledAt` and `UpdatedAt`. It throws `InvalidOperationException` when the status is not `CheckingOut`.
- [X] T009 [US1] In src/CartApi/Domain/CartService.cs, change `CancelCheckout` to call `cart.CancelCheckout(now)` and `repository.Save(cart)`. It must never call `Delete`. Keep returning false for a missing cart or one that is not in checkout. Replace the outdated XML doc comment with a short description of the new behaviour.
- [X] T010 [US1] In src/CartApi/Program.cs, add `CheckoutCancelledAt` (nullable) to `CartDto` and `ToDto`, as described in contracts/http-api.md (`CartDto`)
- [X] T011 [US1] Update the cancel scenario in src/CartApi/CartApi.http so that `GET /carts/{userId}` after a cancel expects 200 with the cart (not 404)
- [X] T012 [US1] Run `dotnet test CartDemo.slnx` and confirm that all tests pass (8 existing cases, with 1 rewritten, plus 2 new = 10)

**Checkpoint**: The MVP is done. The cart survives a cancel, and this can be demonstrated on its own.

---

## Phase 4: User Story 2 - Shopper controls reminder consent (Priority: P2)

**Goal**: An explicit reminder-consent setting that is off by default and can be turned on or off at any time.

**Independent Test**: A new cart has consent off. Turning it on and then off works, including during checkout, and consent survives add, remove and restarting checkout.

### Tests for User Story 2 ⚠️ (write first, must fail)

- [X] T013 [P] [US2] Create tests/CartApi.Tests/ReminderConsentTests.cs with these tests:
  - a new cart has `ReminderConsent == false`
  - `SetReminderConsent(true)` turns it on
  - `SetReminderConsent(false)` withdraws it
  - consent can be changed while the cart is `CheckingOut`
  - consent stays on after `AddItem`, `RemoveItem` and `StartCheckout`
  - `SetReminderConsent` for a missing cart returns null
- [X] T014 [US2] Run `dotnet test CartDemo.slnx` and confirm that the T013 tests fail

### Implementation for User Story 2

- [X] T015 [US2] In src/CartApi/Domain/Cart.cs, add `ReminderConsent` (data-model.md `Cart.ReminderConsent`) and `SetReminderConsent(bool value, DateTimeOffset now)`. It must not call `EnsureActive` (research.md R7) and must set `UpdatedAt`.
- [X] T016 [US2] Add `Cart? SetReminderConsent(string userId, bool consent)` in src/CartApi/Domain/CartService.cs. It returns null when the cart is missing, and otherwise saves the cart and returns it.
- [X] T017 [US2] In src/CartApi/Program.cs, add `PUT /carts/{userId}/reminder-consent` with a `SetConsentRequest(bool Consent)` record, returning 200 with `CartDto` or 404. Add `ReminderConsent` to `CartDto`. See contracts/http-api.md.
- [X] T018 [US2] Add a consent request to src/CartApi/CartApi.http
- [X] T019 [US2] Run `dotnet test CartDemo.slnx` and confirm that all tests pass

**Checkpoint**: US1 and US2 both work on their own.

---

## Phase 5: User Story 3 - Marketing lists due carts and records sent reminders (Priority: P3)

**Goal**: The API decides which carts are due (24 h, 72 h, 30 days, max 2, consent, not empty), lists them, and records sent reminders. Any return by the shopper resets the cycle.

**Independent Test**: A cancelled cart with consent becomes due at 24 h. Recording a reminder makes it not due until 72 h. After a second reminder it is never due again. Not due after 30 days. Adding an item resets the cycle.

### Tests for User Story 3 ⚠️ (write first, must fail)

- [X] T020 [P] [US3] Create tests/CartApi.Tests/ReminderPolicyTests.cs with `ReminderPolicy.IsDue` tests:
  - not due at cancel + 23:59:59, due at cancel + 24 h
  - after 1 reminder, not due at 71:59:59 and due at 72 h
  - after 2 reminders, never due
  - not due at exactly cancel + 30 days
  - not due without consent
  - not due when empty
  - not due when never cancelled
- [X] T021 [P] [US3] Create tests/CartApi.Tests/ReminderServiceTests.cs with these tests:
  - `ListDueReminders` returns only due carts
  - `RecordReminder` on a due cart returns `Recorded`, increments `RemindersSent` and sets `LastReminderAt`
  - an immediate retry returns `NotDue` and changes nothing
  - a missing cart returns `NotFound`
  - `AddItem`, a successful `RemoveItem` and `StartCheckout` each clear `CheckoutCancelledAt`, `RemindersSent` and `LastReminderAt`, but not `ReminderConsent`
  - a no-op `RemoveItem` does not reset
  - a second cancel starts a new cycle with `RemindersSent == 0`
- [X] T022 [US3] Run `dotnet test CartDemo.slnx` and confirm that the T020–T021 tests fail

### Implementation for User Story 3

- [X] T023 [P] [US3] Create src/CartApi/Domain/ReminderPolicy.cs with the constants and `IsDue(Cart cart, DateTimeOffset now)`, exactly as in data-model.md `ReminderPolicy` (boundaries per research.md R2)
- [X] T024 [US3] In src/CartApi/Domain/Cart.cs:
  - add `RemindersSent` (data-model.md `Cart.RemindersSent`) and `LastReminderAt` (data-model.md `Cart.LastReminderAt`)
  - add `RecordReminder(DateTimeOffset now)`, which throws `InvalidOperationException` when `!ReminderPolicy.IsDue(this, now)`
  - add a private `ResetReminderCycle()` that clears `Cart.CheckoutCancelledAt`, `Cart.RemindersSent` and `Cart.LastReminderAt`
  - call `ResetReminderCycle()` from `AddItem`, from `RemoveItem` only when an item was removed, and from `StartCheckout` (research.md R3)
  - make `CancelCheckout` also reset `RemindersSent` and `LastReminderAt` (data-model.md transitions)
- [X] T025 [P] [US3] Add `IReadOnlyCollection<Cart> GetAll()` to `ICartRepository` and implement it in `InMemoryCartRepository` as a snapshot taken under the lock, in src/CartApi/Domain/ICartRepository.cs (research.md R4)
- [X] T026 [US3] In src/CartApi/Domain/CartService.cs, add `IReadOnlyList<Cart> ListDueReminders()` (filters `GetAll()` with `ReminderPolicy.IsDue` at clock now) and `RecordReminderResult RecordReminder(string userId)`, where the enum is `Recorded`, `NotDue` or `NotFound`. It saves the cart on `Recorded`.
- [X] T027 [US3] In src/CartApi/Program.cs, add:
  - `GET /carts/reminders/due`, returning a `DueReminderDto` list
  - `POST /carts/{userId}/reminders`, mapping the result to 204, 409 with `{ error }`, or 404
  - `RemindersSent` in `CartDto`
  - see contracts/http-api.md
- [X] T028 [US3] Add the due-list and record-reminder requests to src/CartApi/CartApi.http
- [X] T029 [US3] Run `dotnet test CartDemo.slnx` and confirm that all tests pass

**Checkpoint**: All three stories work.

---

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T030 [P] Update the expected test count in README.md to match the new total
- [X] T031 Walk through the manual steps in specs/001-keep-cart-after-cancel/quickstart.md using `dotnet run --project src/CartApi`
- [X] T032 Check that no production code uses `DateTime.Now`, `DateTime.UtcNow` or `DateTimeOffset.Now` (constitution III), and that no new PackageReference was added to src/CartApi/CartApi.csproj (constitution IV)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: T001 → T002 (T002 uses `TestClock`)
- **Foundational (Phase 2)**: T003 after Setup. It blocks all stories.
- **US1 (Phase 3)**: after Phase 2
- **US2 (Phase 4)**: after Phase 2. It doesn't need US1 functionally, but it edits the same files (`Cart.cs`, `CartService.cs`, `Program.cs`), so do it after US1 to avoid conflicts.
- **US3 (Phase 5)**: needs `CheckoutCancelledAt` (US1) and `ReminderConsent` (US2), so it runs after both.
- **Polish (Phase 6)**: after the stories you plan to deliver

### Within Each Story

Tests first, then a red run, then domain (`Cart` / `ReminderPolicy`), then the service, then the endpoint, then `.http`, then a green run.

### Parallel Opportunities

- US2: T013 can be written at the same time as US1 implementation (new file).
- US3: T020 and T021 (separate new test files), and T023 and T025 (separate source files).
- Polish: T030 at the same time as T031.

---

## Parallel Example: User Story 3

```text
Task: "T020 IsDue boundary tests in tests/CartApi.Tests/ReminderPolicyTests.cs"
Task: "T021 Service tests in tests/CartApi.Tests/ReminderServiceTests.cs"
# after the red run (T022):
Task: "T023 ReminderPolicy in src/CartApi/Domain/ReminderPolicy.cs"
Task: "T025 GetAll in src/CartApi/Domain/ICartRepository.cs"
```

---

## Implementation Strategy

### MVP First (demo scope)

1. Phase 1 Setup (T001–T002), then Phase 2 baseline (T003)
2. Phase 3 US1 (T004–T012)
3. **STOP and VALIDATE**: `dotnet test` is green, and in `CartApi.http` the cart still exists after a cancel. This is the demo's end point (docs/demo-script.md).

### Incremental Delivery

Each phase is one short PR (constitution VI): Setup + Foundational, then US1, then US2, then US3, then Polish.

---

## Notes

- `ReminderServiceTests.cs` is a second US3 test file added next to the `ReminderPolicyTests.cs` named in plan.md, so the policy tests and the service tests can be written in parallel.
- quickstart.md step 8 (reset on return) can only be checked after US3.
