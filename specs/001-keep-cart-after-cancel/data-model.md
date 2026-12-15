# Data Model: Keep Cart After Cancel & Abandoned-Cart Reminders

## Cart (aggregate, existing, extended)

| Field | Type | Default | New? | Notes |
|-------|------|---------|------|-------|
| `UserId` | string | required | | Identity. One cart per user. |
| `CreatedAt` / `UpdatedAt` | DateTimeOffset | now | | Unchanged behaviour |
| `Status` | `CartStatus` (`Active`, `CheckingOut`) | `Active` | | **No new status values** |
| `Items` | `CartItem[]` | empty | | Prices are saved snapshots. Unchanged. |
| `CheckoutCancelledAt` | DateTimeOffset? | null | ✅ | Set on cancel, cleared on return |
| `ReminderConsent` | bool | `false` | ✅ | Explicit. Only changed by a consent request. |
| `RemindersSent` | int | 0 | ✅ | Count in the current cycle, from 0 to 2 |
| `LastReminderAt` | DateTimeOffset? | null | ✅ | Set when a reminder is recorded, cleared on return |

### Invariants / validation

- `RemindersSent` is in `0..ReminderPolicy.MaxReminders`.
- `RemindersSent > 0` implies `CheckoutCancelledAt != null` and `LastReminderAt != null`.
- `CheckoutCancelledAt != null` implies `Status == Active`.

### Operations and state transitions

| Operation | Precondition | Effect |
|-----------|--------------|--------|
| `CancelCheckout(now)` | `Status == CheckingOut` | `Status = Active`, `CheckoutCancelledAt = now`, `RemindersSent = 0`, `LastReminderAt = null`, `UpdatedAt = now`. Items are untouched. |
| `AddItem(..., now)` | `Status == Active` | Existing behaviour, plus **reset cycle** |
| `RemoveItem(id, now)` | `Status == Active` | Existing behaviour. **Reset cycle** only if an item was removed. |
| `StartCheckout(now)` | `Active`, not empty | Existing behaviour, plus **reset cycle** |
| `SetReminderConsent(bool, now)` | any status | `ReminderConsent = value`, `UpdatedAt = now`. Does **not** reset the cycle. |
| `RecordReminder(now)` | `ReminderPolicy.IsDue(this, now)` | `RemindersSent++`, `LastReminderAt = now`. Throws `InvalidOperationException` if not due. |

**Reset cycle** means `CheckoutCancelledAt = null`, `RemindersSent = 0` and `LastReminderAt = null`.

```text
           StartCheckout                     CancelCheckout
 Active ─────────────────▶ CheckingOut ─────────────────▶ Active + CheckoutCancelledAt
   ▲                                                         │   (reminder cycle running)
   └──────── AddItem / RemoveItem / StartCheckout ◀──────────┘   (reset cycle)
```

## ReminderPolicy (new, static, domain)

| Constant | Value |
|----------|-------|
| `FirstReminderAfter` | 24 hours |
| `SecondReminderAfter` | 72 hours |
| `ReminderWindow` | 30 days |
| `MaxReminders` | 2 |

`IsDue(cart, now)` is true only when **all** of the following hold:

1. `cart.ReminderConsent`
2. `!cart.IsEmpty`
3. `cart.CheckoutCancelledAt is { } c`
4. `now < c + ReminderWindow`
5. `cart.RemindersSent < MaxReminders`
6. `now >= c + (RemindersSent == 0 ? FirstReminderAfter : SecondReminderAfter)`

## CartItem (existing, unchanged)

`ProductId`, `Quantity`, `UnitPrice` (saved snapshot), and the computed `LineTotal`.

## Repository

`ICartRepository` gains `IReadOnlyCollection<Cart> GetAll()`, which returns a snapshot. `Delete` is no longer called by cancel but stays on the interface.
