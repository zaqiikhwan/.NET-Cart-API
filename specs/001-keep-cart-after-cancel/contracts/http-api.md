# HTTP Contract: Cart API changes for CART-142

All bodies are JSON. Times are ISO-8601 `DateTimeOffset`.

## Changed: `CartDto` (returned by `GET /carts/{userId}` and other cart responses)

```json
{
  "userId": "u1",
  "status": "Active",
  "items": [{ "productId": "p1", "quantity": 2, "unitPrice": 10.0, "lineTotal": 20.0 }],
  "total": 20.0,
  "updatedAt": "2026-12-15T09:00:00+00:00",
  "checkoutCancelledAt": "2026-12-15T09:00:00+00:00",
  "reminderConsent": false,
  "remindersSent": 0
}
```

The new fields are `checkoutCancelledAt` (nullable), `reminderConsent` and `remindersSent`. All existing fields are unchanged.

## Changed: `POST /carts/{userId}/checkout/cancel` (US1)

| Case | Response |
|------|----------|
| Cart is in checkout | **204 No Content**. The cart is **kept**, `Active`, and `checkoutCancelledAt` is set. |
| Cart exists but is not in checkout | 404 (unchanged) |
| No cart | 404 (unchanged) |

## New: `PUT /carts/{userId}/reminder-consent` (US2)

Request: `{ "consent": true }`

| Case | Response |
|------|----------|
| Cart exists (any status) | **200 OK** with `CartDto` |
| No cart | **404** |

## New: `GET /carts/reminders/due` (US3)

Response **200 OK**: an array (possibly empty) of `DueReminderDto` objects.

```json
[
  {
    "userId": "u1",
    "items": [{ "productId": "p1", "quantity": 2, "unitPrice": 10.0, "lineTotal": 20.0 }],
    "total": 20.0,
    "checkoutCancelledAt": "2026-12-15T09:00:00+00:00",
    "remindersSent": 0
  }
]
```

Only carts for which `ReminderPolicy.IsDue(cart, now)` is true are returned. The endpoint has no auth, which is a known risk in the spec.

## New: `POST /carts/{userId}/reminders` (US3)

Request: no body.

| Case | Response |
|------|----------|
| Cart is due | **204 No Content**. `remindersSent` goes up by 1 and the last-reminder time is set. |
| Cart exists but is not due | **409 Conflict** `{ "error": "Cart is not due for a reminder." }`. Nothing changes. |
| No cart | **404** |
