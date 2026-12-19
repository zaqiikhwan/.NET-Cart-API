# HTTP Contract: Cart API (CART-142 + Production Hardening)

All bodies are JSON. Times are ISO-8601 `DateTimeOffset`.
All error responses (`400`, `409`, `412`, `429`) use RFC 7807 `ProblemDetails` (`application/problem+json`).

## Authentication, Isolation & Rate Limiting

- **Shopper endpoints** (`/carts/{userId}/...`) require `Authorization: Bearer <jwt>` with `role = Shopper` and `sub = {userId}`.
  - Missing/invalid token → `401 Unauthorized`.
  - Valid token for a different `userId` → `403 Forbidden` (per-user isolation).
  - Dev helper: `POST /auth/token` with `{ "userId": "zaqi" }` mints a signed JWT when `Auth:Jwt:EnableDevTokenEndpoint` is enabled.
- **Marketing endpoints** (`/carts/reminders/due`, `/carts/{userId}/reminders`) require `X-Api-Key: <MarketingApiKey>`.
- **Public endpoints** (`/`, `/health`, `/openapi/v1.json`, `/docs`) require no auth.
- Protected endpoints enforce fixed-window rate limiting (`429 Too Many Requests` with `ProblemDetails`).

## Optimistic Concurrency (`ETag` / `If-Match`)

- Cart responses include an `ETag: "<version>"` header and a `version` field in `CartDto`.
- Mutating shopper endpoints accept an optional `If-Match: "<version>"` header; a stale tag returns `412 Precondition Failed` (`ProblemDetails`).
- Concurrent conflicting saves at the database layer return `409 Conflict` (`ProblemDetails`).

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
  "remindersSent": 0,
  "version": 4
}
```

## `POST /carts/{userId}/checkout` (Shopper)

| Case | Response |
|------|----------|
| Cart is active and non-empty | **200 OK** with `CartDto` + `ETag` |
| Cart is empty or already checking out | **400 Bad Request** (`ProblemDetails`) |
| No cart | **404 Not Found** |
| Stale `If-Match` | **412 Precondition Failed** (`ProblemDetails`) |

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
| Cart exists (any status) | **200 OK** with `CartDto` + `ETag` |
| No cart | **404 Not Found** |

## `GET /carts/reminders/due` (Marketing, US3)

Response **200 OK**: an array (possibly empty) of `DueReminderDto` objects.

## `POST /carts/{userId}/reminders` (Marketing, US3)

| Case | Response |
|------|----------|
| Cart is due | **204 No Content** |
| Cart exists but is not due | **409 Conflict** (`ProblemDetails`) |
| No cart | **404 Not Found** |

## Public Operational Endpoints

- `GET /health` → **200 OK** (`Healthy` when SQLite is reachable)
- `GET /openapi/v1.json` → **200 OK** OpenAPI 3.x document
- `GET /docs` → **200 OK** Interactive Scalar API reference
