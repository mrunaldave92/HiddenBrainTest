# Architecture Overview

## Purpose and scope

This document records the implementation architecture for the Property Showing Booking API take-home. The target is C# / .NET 8, SQLite, and a three-hour delivery window. The assignment requirements in the supplied document remain authoritative. Authentication is out of scope; the request `actor` is demo input, not verified identity.

## Solution shape

```mermaid
flowchart LR
  API[ASP.NET Core API] --> APP[Application use cases]
  API --> INFRA[Infrastructure composition and persistence]
  APP --> DOMAIN[Domain rules and entities]
  INFRA --> APP
  INFRA --> DOMAIN
  INFRA --> DB[(SQLite)]
```

- **Domain**: `ShowingSlot`, `Booking`, `BookingHistory`, booking states, and business invariants. No ASP.NET Core or EF Core dependency.
- **Application**: use cases, input/result models, validation contracts, and persistence interfaces. Depends on Domain.
- **Infrastructure**: EF Core `DbContext`, SQLite mapping, migrations, and persistence implementations. Implements Application interfaces.
- **API**: controllers, HTTP mapping, dependency-injection composition, ProblemDetails, global exception handling, Serilog, and OpenAPI.

The API is the composition root and may reference both Application and Infrastructure. Runtime calls go through Application interfaces; Infrastructure implements those ports.

## Booking request flow and consistency

1. `POST /slots/{id}/bookings` validates the request and loads the slot through an Application use case.
2. Infrastructure begins a SQLite transaction and atomically increments the slot's booked-seat counter only when `bookedSeats + partySize <= capacity`.
3. In the same transaction, it inserts the Confirmed booking and its initial history event, then commits.
4. No available seats or a duplicate active booking maps to 409. Missing slots map to 404. If bounded SQLite lock retries are exhausted, return 503; no partial writes may remain.

Use a database uniqueness constraint for one active Confirmed booking per normalized renter email and slot. Cancellation uses a guarded Confirmed-to-Cancelled update and releases seats once in the same transaction as its history event. The database is the concurrency boundary; an in-memory check alone is insufficient.

## Time handling

Accept only ISO 8601 timestamps containing `Z` or an explicit UTC offset for `startsAt`, `from`, and `to`. Parse as `DateTimeOffset`, normalize to UTC at the API/Application boundary, and persist UTC `DateTime` values for SQLite. Reject timestamps without an offset as 400. Obtain the current instant from `TimeProvider`; pass UTC `now` into Domain rules rather than reading the clock inside Domain. Date filters use `from` inclusive and `to` exclusive.

## HTTP contract

| Endpoint | Purpose | Main outcomes |
|---|---|---|
| `POST /slots` | Create a showing slot | 201, 400 |
| `GET /slots` | Filtered and paged slot list | 200, 400 |
| `GET /slots/{slotId}` | Optional slot lookup | 200, 404 |
| `POST /slots/{slotId}/bookings` | Create a booking | 201, 400, 404, 409, 503 |
| `GET /bookings/{bookingId}` | Optional booking lookup | 200, 404 |
| `POST /bookings/{bookingId}/transitions` | Apply a permitted state transition | 200, 400, 404, 409 |
| `GET /bookings/{bookingId}/history` | Read append-only booking history | 200, 404 |

Use explicit, stable route names. Return ProblemDetails for expected client/business errors; the global exception handler returns a generic 500 with a trace ID and no internal details. POST item GET routes are optional; only emit a resolvable `Location` header when the matching GET route exists.

## Guardrails and behavior evaluations

- Validate requests at the API boundary; keep expected failures typed; rely on database constraints and atomic transactions for capacity and active-booking invariants. Return generic ProblemDetails for unexpected errors and never log renter PII or request bodies.
- Use `.editorconfig`, nullable reference types, and GitHub Actions CI for restore, formatting, build, unit tests, and integration/API E2E tests. Fail restore on known NuGet vulnerability advisories. Run CI for pull requests to `development` and `main`; configure passing CI as a required check on protected `main` once repository administration access is available.
- The eval set is a deterministic acceptance suite: timestamp normalization, input bounds, list filters and ordering, duplicate/full booking conflicts, concurrent last-seat requests, transition actor/time rules, single seat release on cancellation, complete history, and safe HTTP error responses. An LLM eval framework adds no value to this deterministic API.

## Dependency injection lifetimes

| Service | Lifetime | Reason |
|---|---|---|
| EF Core `DbContext` | Scoped | One request/operation unit of work |
| Repositories and application use cases | Scoped | Share the request transaction and scoped dependencies |
| Stateless validators | Transient | Cheap, stateless request validation |
| `TimeProvider.System` | Singleton | Thread-safe system clock abstraction |
| Exception handler | Singleton/stateless | Must not capture scoped services |

Never inject a scoped service into a singleton.

## Logging, errors, and identity

Use Serilog request logging with method, path, status, elapsed time, and trace/correlation ID. Do not log renter email, credentials, tokens, or request bodies. Map typed Application outcomes at the API boundary. Unexpected exceptions go through the global handler; do not expose stack traces. JWT/OIDC authentication can be added later, with actor identity derived from validated claims; it is not part of this assignment.

## Data and verification

SQLite lives at `src/PropertyShowing.Api/App_Data/property-showing.db` for local runtime use and is ignored by Git. EF migrations live in Infrastructure. Unit tests cover pure Domain/Application rules. API-level end-to-end tests use `WebApplicationFactory<Program>` to exercise the complete ASP.NET Core pipeline against file-backed SQLite for persistence, HTTP responses, and concurrent last-seat bookings. After each module, run focused tests, the full available unit and API E2E suite, and `dotnet build`; before Module 4, run all available unit/persistence checks. EF Core InMemory is not a substitute for the concurrency check.

The implementation plan and one-module-at-a-time execution rules are in `tasks/plan.md` and `AGENTS.md`.
