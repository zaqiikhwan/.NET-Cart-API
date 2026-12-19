# Implementation Plan: Keep Cart After Cancel & Abandoned-Cart Reminders

**Branch**: `001-keep-cart-after-cancel` (work currently on `main`) | **Date**: 2026-12-15 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/001-keep-cart-after-cancel/spec.md`

## Summary

Cancelling checkout stops deleting the cart. Instead the cart goes back to `Active` and stamps `CheckoutCancelledAt`. The `Cart` aggregate gains explicit reminder state: `ReminderConsent`, `RemindersSent` and `LastReminderAt`. A domain policy with fixed constants (24 h, 72 h, 30 days, max 2) decides whether a cart is due, using the injected `TimeProvider`. Two marketing-facing endpoints are added: list due carts, and record a sent reminder. A consent endpoint is also added. The work stays in the existing .NET 10 minimal API with the in-memory repository and xUnit tests, and adds no new packages.

## Technical Context

**Language/Version**: C# / .NET 10 (`net10.0`, `Microsoft.NET.Sdk.Web`)

**Primary Dependencies**: ASP.NET Core minimal APIs (in-box only, no NuGet packages in `CartApi.csproj`)

**Storage**: `InMemoryCartRepository` (singleton `Dictionary<string, Cart>` with a lock). Data is lost on restart, which is an accepted risk in the spec.

**Testing**: xUnit 2.9.3 in `tests/CartApi.Tests`, using service-level tests with the real in-memory repository and a `FixedClock : TimeProvider`

**Target Platform**: Any OS that runs the .NET 10 runtime (demo runs on Windows dev machines)

**Project Type**: Web service (single project plus a test project)

**Performance Goals**: Demo scale. Listing due carts is a linear scan over the in-memory carts, which is fine at this scale.

**Constraints**: Use `TimeProvider` only (no `DateTime.Now`). Domain rules live in `src/CartApi/Domain`. No new packages. Every behaviour change starts with a failing test.

**Scale/Scope**: One cart per user id. Three user stories, and the MVP is User Story 1 only.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

`.specify/memory/constitution.md` is still the unfilled template. The gates below come from the intended principles in `docs/constitution-input.md`.

| # | Principle | Pre-design | Post-design |
|---|-----------|-----------|-------------|
| 1 | Behaviour changes start with a failing test | ✅ Plan orders a test before each change (see quickstart) | ✅ |
| 2 | Domain rules in `src/CartApi/Domain`, not endpoint handlers | ✅ Due-ness, reset and cancel rules sit on `Cart` and `ReminderPolicy`, and endpoints only map results to HTTP | ✅ |
| 3 | `TimeProvider` for anything time-based | ✅ `CartService` passes `now` from `TimeProvider` into the domain | ✅ |
| 4 | No new NuGet packages or infrastructure | ✅ No packages, scheduler or email. The repository gains one query method. | ✅ |
| 5 | Personal data (consent) explicit, never assumed | ✅ `ReminderConsent` is a stored bool, default `false`, changed only by an explicit request | ✅ |
| 6 | Tasks small enough for one short PR | ✅ Work is split per user story (US1 → US2 → US3) | ✅ |

No violations, so Complexity Tracking is empty.

## Project Structure

### Documentation (this feature)

```text
specs/001-keep-cart-after-cancel/
├── plan.md              # This file
├── research.md          # Phase 0 output
├── data-model.md        # Phase 1 output
├── quickstart.md        # Phase 1 output
├── contracts/
│   └── http-api.md      # Phase 1 output
├── checklists/
│   └── requirements.md  # From /speckit-specify
└── tasks.md             # Phase 2 output (/speckit-tasks, not created here)
```

### Source Code (repository root)

```text
src/CartApi/
├── Program.cs                 # Endpoints + DTOs (add consent, due list, record-reminder; extend CartDto)
├── CartApi.http               # Update the cancel scenario; add reminder requests
└── Domain/
    ├── Cart.cs                # Cancel/consent/reminder state + transitions
    ├── ReminderPolicy.cs      # NEW: constants + IsDue(cart, now)
    ├── CartService.cs         # CancelCheckout keeps cart; SetConsent; ListDueReminders; RecordReminder
    └── ICartRepository.cs     # + GetAll() on interface and in-memory impl

tests/CartApi.Tests/
├── CartServiceTests.cs        # Rewrite CancelCheckout_currently_deletes_the_cart; US1 tests
├── ReminderConsentTests.cs    # NEW (US2)
└── ReminderPolicyTests.cs     # NEW (US3: due-ness boundaries, record, reset)
```

**Structure Decision**: Keep the existing single web project (`src/CartApi`) and test project (`tests/CartApi.Tests`). All rules go in `Domain/`, and `Program.cs` only gains thin endpoint mappings and DTO fields.

## Complexity Tracking

No constitution violations, so nothing to justify.
