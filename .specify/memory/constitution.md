# Cart API Constitution

## Core Principles

### I. Test-First (NON-NEGOTIABLE)

Every behaviour change MUST start with a failing test in `tests/CartApi.Tests`. The test is
written, seen to fail for the expected reason, and only then made to pass. A change that
alters an existing behaviour MUST update or replace the test that described the old behaviour.

Rationale: tests are the executable record of agreed behaviour, and failing first proves the
test actually checks something.

### II. Domain Rules in the Domain

Business rules (validation, state transitions, eligibility decisions) MUST live in
`src/CartApi/Domain`. Endpoint handlers in `Program.cs` MUST only translate HTTP requests into
domain calls and map results or exceptions to HTTP responses.

Rationale: rules stay testable without HTTP and do not drift between endpoints.

### III. Time via TimeProvider

Anything time-based MUST obtain the current time from an injected `TimeProvider`.
`DateTime.Now`, `DateTime.UtcNow` and `DateTimeOffset.Now` MUST NOT be used in production code.

Rationale: tests control time precisely and can check exact boundaries.

### IV. Simplicity (No New Packages or Infrastructure)

New NuGet packages, databases, schedulers, message brokers or other infrastructure MUST NOT be
added unless the feature specification explicitly requires them. Prefer the smallest change to
existing types.

Rationale: this is a small demo service, and every dependency adds review and operational cost.

### V. Explicit Personal Data

Personal data, including marketing consent, MUST be modelled as explicit fields in the data
model. It MUST default to the privacy-preserving value and MUST only change through an explicit
action of the person it concerns. It MUST NOT be inferred or assumed.

Rationale: consent and personal data carry legal weight, and implicit defaults cause violations.

### VI. Small, Reviewable Changes

Each task MUST be small enough to review in one short pull request. Larger features MUST be
split into independently deliverable slices, such as one per user story.

Rationale: small changes are reviewed properly and are easy to revert.

## Technology Constraints

- .NET 10 (`net10.0`) ASP.NET Core minimal API in `src/CartApi`.
- xUnit test project in `tests/CartApi.Tests`, using the solution `CartDemo.slnx`.
- Storage is the in-memory repository unless a specification requires otherwise.

## Development Workflow

- Features follow the Spec Kit flow: specify → plan → tasks → implement.
- Ambiguous tickets are clarified (for example with `/grill-me`) before specification.
- `dotnet test CartDemo.slnx` MUST pass before a change is merged.

## Governance

This constitution supersedes other development practices for this repository. Every plan MUST
include a Constitution Check against these principles, and any violation MUST be justified in
the plan's Complexity Tracking table.

Amendments are made through `/speckit-constitution`, recorded in the Sync Impact Report, and
versioned with semantic versioning: MAJOR for removing or redefining a principle, MINOR for
adding a principle or section, and PATCH for clarifications. Reviewers check compliance on
every pull request.

**Version**: 1.0.0 | **Ratified**: 2026-12-15 | **Last Amended**: 2026-12-15
