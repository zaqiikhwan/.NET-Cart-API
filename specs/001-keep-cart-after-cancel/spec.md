# Feature Specification: Keep Cart After Cancel & Abandoned-Cart Reminders

**Feature Branch**: `001-keep-cart-after-cancel`

**Created**: 2026-12-15

**Status**: Draft

**Input**: User description: "CART-142: Keep the cart when checkout is cancelled and support abandoned-cart reminders. Cancelling checkout no longer deletes the cart; it returns to Active with items and prices unchanged and the cancel time recorded. Explicit reminder consent (default off). A cart is due for a reminder when consent is given, it is not empty, it was cancelled less than 30 days ago, fewer than 2 reminders were sent, and the next step is reached (24h, then 72h after cancel). An external marketing tool lists due carts and records each sent reminder; the Cart API never sends messages itself. Any return activity resets the reminder cycle."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cart is kept when checkout is cancelled (Priority: P1) 🎯 MVP

A shopper starts checkout, changes their mind and cancels. Today the whole cart is thrown away. After this change the cart stays exactly as it was (same items, same prices), becomes editable again, and the system remembers when the checkout was cancelled.

**Why this priority**: This is the core of ticket CART-142 and the prerequisite for any reminder. Without a kept cart there is nothing to remind the shopper about. On its own it already improves the shopper's experience: they can come back and continue.

**Independent Test**: Add items, start checkout, cancel, then view the cart. The cart still exists with the same items and total, is editable, and shows the cancel time.

**Acceptance Scenarios**:

1. **Given** a cart with items in checkout, **When** the shopper cancels checkout, **Then** the cart still exists with the same items, unit prices and total.
2. **Given** a cart with items in checkout, **When** the shopper cancels checkout, **Then** the cart is editable again (items can be added and removed) and the cancel time is recorded.
3. **Given** a cart that is not in checkout, **When** a cancel is requested, **Then** nothing changes and the request is reported as having no effect (same as today).
4. **Given** no cart exists for the shopper, **When** a cancel is requested, **Then** the request is reported as not found (same as today).

---

### User Story 2 - Shopper controls reminder consent (Priority: P2)

A shopper can explicitly agree to, or withdraw from, receiving reminders about their cart. Consent is off unless the shopper turns it on. Withdrawing it stops all further reminders immediately.

**Why this priority**: Reminders are marketing messages and must not be sent without explicit consent. This must exist before any reminder can be sent, but it adds no value until reminders exist.

**Independent Test**: Check that a new cart has consent off, turn it on, confirm it is on, turn it off, confirm it is off.

**Acceptance Scenarios**:

1. **Given** a new cart, **When** it is viewed, **Then** reminder consent is off.
2. **Given** a cart with consent off, **When** the shopper gives consent, **Then** consent is recorded as on.
3. **Given** a cancelled cart with consent on that is due for a reminder, **When** the shopper withdraws consent, **Then** the cart is no longer due for any reminder.
4. **Given** a cart with consent on, **When** the shopper returns and edits the cart or restarts checkout, **Then** consent stays on.
5. **Given** no cart exists for the shopper, **When** consent is set, **Then** the request is reported as not found.

---

### User Story 3 - Marketing lists due carts and records sent reminders (Priority: P3)

An external marketing tool asks the Cart API which carts are due for a reminder right now, sends the message through its own channel, and then reports back that it sent the reminder. The Cart API decides eligibility and keeps count. It never sends messages itself.

**Why this priority**: This delivers Marketing's goal of winning back abandoned carts, but it depends on Stories 1 and 2.

**Independent Test**: Create a cancelled cart with consent, move the clock forward 24 hours, confirm the cart is listed as due, record a reminder, confirm it is no longer due until 72 hours after cancel, record a second reminder, confirm it is never due again.

**Acceptance Scenarios**:

1. **Given** a non-empty cart with consent on, cancelled 24 hours ago, with no reminders sent, **When** due carts are listed, **Then** the cart is included with its shopper id, items, total, cancel time and the number of reminders sent.
2. **Given** the same cart cancelled less than 24 hours ago, **When** due carts are listed, **Then** it is not included.
3. **Given** a due cart, **When** a sent reminder is recorded, **Then** the reminder count goes up by one, the time of the last reminder is recorded, and the request succeeds.
4. **Given** a cart that has had 1 reminder, **When** due carts are listed between 24 and 72 hours after cancel, **Then** it is not included. **When** listed at or after 72 hours, **Then** it is included.
5. **Given** a cart that has had 2 reminders, **When** due carts are listed at any later time, **Then** it is not included.
6. **Given** a cancelled cart with consent on, **When** due carts are listed 30 days or more after cancel, **Then** it is not included.
7. **Given** a cart that is not due (no consent, too early, cap reached, outside the 30-day window, empty or never cancelled), **When** a sent reminder is recorded, **Then** the request is rejected as "not due" and nothing changes.
8. **Given** no cart exists for the shopper, **When** a sent reminder is recorded, **Then** the request is reported as not found.

---

### Edge Cases

- **Shopper returns after cancel**: adding or removing an item, or starting checkout again, clears the cancel time, the reminder count and the last-reminder time. The cart stops being due.
- **Cancel again later**: if the shopper restarts checkout and cancels again, a new reminder cycle starts from the new cancel time with a count of zero.
- **Cart emptied after cancel**: an empty cart is never due. Emptying it also counts as a return, so the reminder state resets.
- **Retry by the marketing tool**: recording the same reminder twice in a row means the second attempt is "not due" (the next step is not reached yet), so reminders are never double-counted.
- **Exactly on the boundary**: a cart becomes due at exactly 24 h and 72 h after cancel, and stops being eligible at exactly 30 days after cancel.
- **Cart never deleted**: carts older than 30 days remain stored but are never due again.
- **Prices**: the kept cart shows the prices that were saved. No repricing and no stock check happen on cancel or in reminders.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Cancelling checkout MUST NOT delete the cart.
- **FR-002**: After cancel, the cart MUST be in the normal editable state with items, quantities and unit prices unchanged.
- **FR-003**: The system MUST record the time checkout was cancelled.
- **FR-004**: Carts MUST NOT be deleted automatically by the system.
- **FR-005**: Each cart MUST have an explicit reminder-consent setting that is off by default.
- **FR-006**: Shoppers MUST be able to turn reminder consent on and off for their cart.
- **FR-007**: A cart MUST be considered due for a reminder only when all of the following hold: consent is on, the cart is not empty, checkout was cancelled less than 30 days ago, fewer than 2 reminders have been sent in the current cycle, and the current time has reached the next step (24 hours after cancel for the first reminder, 72 hours after cancel for the second).
- **FR-008**: The system MUST provide a list of all carts that are due right now, including for each one the shopper id, items, total, cancel time and number of reminders sent.
- **FR-009**: The system MUST let an external sender record that a reminder was sent for a cart. The record MUST be accepted only if the cart is due at that moment, in which case the reminder count increases by one and the last-reminder time is recorded.
- **FR-010**: Recording a reminder for a cart that is not due MUST be rejected with a "not due" outcome and change nothing. Recording a reminder for a missing cart MUST be rejected with a "not found" outcome.
- **FR-011**: Adding an item, removing an item or starting checkout MUST clear the cancel time, the reminder count and the last-reminder time. Consent MUST NOT change.
- **FR-012**: The system MUST NOT send any reminder message itself.
- **FR-013**: The reminder thresholds (24 h, 72 h, 30 days, maximum of 2) MUST be fixed, named values in the business rules and not configurable in this release.
- **FR-014**: All time-based decisions MUST use the system's single injectable clock so they can be tested at exact times.

### Key Entities

- **Cart**: one per shopper (identified by shopper id). Holds items, status (editable or in checkout), timestamps, and the new fields: checkout-cancelled time (optional), reminder consent (yes/no, default no), reminders sent in the current cycle (count, default 0) and last-reminder time (optional).
- **Cart Item**: product, quantity and the unit price saved when the item was added. Unchanged by this feature.
- **Due Reminder (view)**: a read-only projection of a due cart for the marketing tool: shopper id, items, total, cancel time and reminders sent.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of carts that have checkout cancelled still exist afterwards with identical items and total.
- **SC-002**: 0 carts without explicit consent ever appear in the due list or have a reminder recorded.
- **SC-003**: No cart ever has more than 2 reminders recorded per cancel cycle, and none is recorded earlier than 24 hours after cancel or 30 days or more after cancel.
- **SC-004**: A shopper who returns to their cart stops appearing in the due list immediately after their first action.
- **SC-005**: Marketing can obtain the full list of due carts in a single request and needs no other data source to decide eligibility.

## Assumptions

- **Identity**: there is no authentication. Every shopper id is treated the same way, and the guest vs logged-in distinction is out of scope (future auth ticket).
- **Known risk, unprotected listing**: anyone who can reach the service can list due carts. This is accepted for this ticket and will be addressed by the future auth ticket.
- **Known risk, storage**: carts are kept in memory, so they survive a cancel but not a service restart. Durable storage is out of scope.
- **Prices and stock**: there is no product catalog or inventory. Saved prices are kept as-is, and repricing and stock checks are out of scope.
- **Sending and contact data**: an external marketing tool owns the message content, channel and shopper contact details. The Cart API only decides eligibility and keeps the count.
- **Delivery scope for the demo**: User Story 1 is the MVP to be built. User Stories 2 and 3 are specified but may be built later.
- **Existing behaviour**: the existing test asserting that cancel deletes the cart is replaced by one asserting that the cart is kept, editable and has a cancel time.
