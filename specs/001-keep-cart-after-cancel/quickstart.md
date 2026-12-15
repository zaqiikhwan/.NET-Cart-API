# Quickstart: Validate CART-142

## Prerequisites

- .NET 10 SDK
- Run from the repository root

## 1. Automated tests (main check)

```powershell
dotnet test CartDemo.slnx
```

Expected results, by stage:

- **US1 (MVP)**: `CancelCheckout_currently_deletes_the_cart` has been replaced by a test asserting that the cart is kept, `Active`, has the same items and total, and has `CheckoutCancelledAt` set to the clock time. All tests pass.
- **US2**: consent defaults to false, can be set and withdrawn, can be changed during checkout, and survives add/remove/restart-checkout.
- **US3**: due-ness at the boundaries: 23h59m (not due), 24h (due), 71h59m after 1 reminder (not due), 72h (due), 30 days (not due), after 2 reminders (never due). Also no consent, empty cart, reset after return, record when not due → rejected, and an immediate retry → rejected.

The tests control time with a test `TimeProvider`. They never wait on real time.

## 2. Manual run (endpoint check)

```powershell
dotnet run --project src/CartApi
```

Use `src/CartApi/CartApi.http` and adjust the port to match `launchSettings.json`.

| Step | Request | Expected |
|------|---------|----------|
| 1 | `POST /carts/u1/items` `{ "productId":"p1","quantity":2,"unitPrice":10 }` | 200, total 20 |
| 2 | `POST /carts/u1/checkout` | 200, status `CheckingOut` |
| 3 | `POST /carts/u1/checkout/cancel` | 204 |
| 4 | `GET /carts/u1` | **200**, status `Active`, total 20, `checkoutCancelledAt` set (before this change: 404) |
| 5 | `PUT /carts/u1/reminder-consent` `{ "consent": true }` | 200, `reminderConsent: true` |
| 6 | `GET /carts/reminders/due` | `[]`, because 24 h have not passed on the real clock |
| 7 | `POST /carts/u1/reminders` | 409, not due |
| 8 | `POST /carts/u1/items` (any item) then `GET /carts/u1` | `checkoutCancelledAt: null`, so the cycle was reset |

The 24 h and 72 h due paths are only checked by the automated tests, because the running app uses `TimeProvider.System`.

See [contracts/http-api.md](./contracts/http-api.md) for the full response shapes and [data-model.md](./data-model.md) for the rules.
