# HTTP Contract: Cart API (CART-142 + Production Hardening)

All bodies are JSON. Times are ISO-8601 `DateTimeOffset`.
All error responses (`400`, `409`, `429`) use RFC 7807 `ProblemDetails` (`application/problem+json`).

## Authentication & Rate Limiting

- **Shopper endpoints** (`/carts/{userId}/...`) require `X-Api-Key: <ShopperApiKey>` (`401` if missing/invalid, `403` if wrong role).
- **Marketing endpoints** (`/carts/reminders/due`, `/carts/{userId}/reminders`) require `X-Api-Key: <MarketingApiKey>`.
- **Public endpoints** (`/`, `/health`, `/openapi/v1.json`, `/docs`) require no API key.
- Protected endpoints enforce fixed-window rate limiting (`429 Too Many Requests` with `ProblemDetails`).

## `CartDto` (returned by `GET /carts/{userId}` and other cart responses)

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

## `POST /carts/{userId}/checkout` (Shopper)

| Case | Response |
|------|----------|
| Cart is active and non-empty | **200 OK** with `CartDto` |
| Cart is empty or already checking out | **400 Bad Request** (`ProblemDetails`) |
| No cart | **404 Not Found** |

## `POST /carts/{userId}/checkout/cancel` (Shopper, US1)

| Case | Response |
|------|----------|
| Cart is in checkout | **204 No Content**. The cart is **kept**, `Active`, and `checkoutCancelledAt` is set. |
| Cart exists but is not in checkout | **409 Conflict** (`ProblemDetails`) |
| No cart | **404 Not Found** |

## `PUT /carts/{userId}/reminder-consent` (Shopper, US2)

Request: `{ "consent": true }`

| Case | Response |
|------|----------|
| Cart exists (any status) | **200 OK** with `CartDto` |
| No cart | **404 Not Found** |

## `GET /carts/reminders/due` (Marketing, US3)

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

## `POST /carts/{userId}/reminders` (Marketing, US3)

Request: no body.

| Case | Response |
|------|----------|
| Cart is due | **204 No Content**. `remindersSent` goes up by 1 and the last-reminder time is set. |
| Cart exists but is not due | **409 Conflict** (`ProblemDetails`: `"Cart is not due for a reminder."`). Nothing changes. |
| No cart | **404 Not Found** |

## Public Operational Endpoints

- `GET /health` → **200 OK** (`Healthy` when SQLite is reachable)
- `GET /openapi/v1.json` → **200 OK** OpenAPI 3.x document
- `GET /docs` → **200 OK** Interactive Scalar API reference
