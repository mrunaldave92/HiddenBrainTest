# Property Showing Booking API Implementation Plan

> **Execution rule:** When the user asks to start, implement one module only, verify it, show the result, and wait for the user's next instruction. Do not auto-start the following module.

**Goal:** Deliver the property showing booking API required by the take-home assignment.

**Architecture:** Use a small Clean Architecture solution with Domain, Application, Infrastructure, and API projects. Keep expected business failures as typed results; use global exception handling for unexpected failures. Use SQLite with EF Core transactions and a database-guarded seat counter.

**Tech Stack:** C#, .NET 8, ASP.NET Core Controllers, EF Core SQLite, xUnit, Serilog.AspNetCore.

**Spec:** `Practical Test- Property Showing Booking API.docx` (user-provided assignment document)

## Global Constraints

- Match the assignment's `.NET 8` target and exact required route paths.
- Slot duration: 15–120 minutes; capacity: 1–20; party size: 1–6; startsAt must be in the future.
- Require ISO 8601 timestamps with `Z` or an explicit UTC offset for `startsAt`, `from`, and `to`; normalize to UTC before validation, persistence, filtering, and ordering. Reject offset-less timestamps with 400.
- Maximum page size is 100; results ordered by slot start time.
- A slot must never exceed capacity, including under concurrent requests.
- No authentication in the take-home scope. The request `actor` field is a demo contract, not proof of identity; disclose this in README.
- SQLite file: `src/PropertyShowing.Api/App_Data/property-showing.db` (local runtime data, ignored by Git). EF migrations live in Infrastructure.
- No MediatR, generic repository framework, or JWT issuer in the 3-hour scope.

## Project/File Map

| Project | Responsibility |
|---|---|
| `src/PropertyShowing.Domain` | Slot, booking, history entities and pure business rules |
| `src/PropertyShowing.Application` | Use cases, request/result models, validation contracts, persistence interfaces |
| `src/PropertyShowing.Infrastructure` | EF Core DbContext, SQLite configuration, migrations, persistence implementations |
| `src/PropertyShowing.Api` | Controllers, DI composition, ProblemDetails/error handling, Serilog, OpenAPI |
| `tests/PropertyShowing.UnitTests` | Domain and application rule tests |
| `tests/PropertyShowing.IntegrationTests` | `WebApplicationFactory` HTTP pipeline tests + file-backed SQLite behavior, including concurrency |

## Guardrails and Evaluation Strategy

- **Runtime guardrails:** Validate untrusted request input at the API boundary; map expected business outcomes to typed results and ProblemDetails; enforce seat capacity and active-booking uniqueness in SQLite; keep unexpected errors generic and logs free of renter PII.
- **Code guardrails:** Add a small `.editorconfig`, enable nullable reference types, and add GitHub Actions CI for restore, format check, build, and all tests. Run CI for pull requests to `development` and `main`; require passing CI before merge. `main` branch protection still needs GitHub administration permission to enforce that rule.
- **API E2E harness:** Use `WebApplicationFactory<Program>` to exercise the real ASP.NET Core HTTP pipeline. Scaffold the test host in Module 1; add its temporary file-backed SQLite override in Module 3, when the DbContext exists. Do not mock persistence in API E2E tests. The existing IntegrationTests project is the API-level E2E suite.
- **After every module:** Add tests with the change, run that module's focused tests, then run the full available unit and integration/E2E suites plus `dotnet build`. Report results and stop for the user's review. Before Module 4, run the available unit/persistence checks; from Module 4 onward, run the complete growing API E2E suite after every module.
- **Deterministic eval scenarios:** (1) slot create and bounds; (2) UTC-offset normalization and offset-less timestamp rejection; (3) list filters/order/page cap; (4) valid booking, duplicate renter, and full slot; (5) concurrent last-seat requests never exceed capacity; (6) allowed/denied actor-state-time transitions; (7) cancellation releases seats exactly once; (8) history records initial and later transitions; (9) HTTP 400/404/409/500/503 shapes and safe trace IDs. These are executable behavior checks, not an AI/LLM eval framework.

## Review Focus

- Last-seat and duplicate-active-booking races: Task 3 and Task 5 integration tests.
- Duplicate cancellation freeing seats twice: Task 6 guarded-transition test.
- Future-start boundaries use an injected UTC `now`; offset timestamps normalize to the same instant, and offset-less API timestamps are rejected: Tasks 2, 4, and 6 tests.
- Missing history events or partial writes: Tasks 5 and 6 transaction tests.
- Invalid DTOs accidentally returned as 500: Tasks 4–7 HTTP response tests.

## Modules

### Module 1: Solution Foundation

**Files:** Create solution and the six projects listed above; add project references, required packages (including `Microsoft.AspNetCore.Mvc.Testing`), `.gitignore`, `.editorconfig`, `Directory.Build.props`, and `.github/workflows/ci.yml`.

**Acceptance:** All projects target `net8.0`; dependency direction is API → Application/Infrastructure, Infrastructure → Application/Domain, Application → Domain; Domain has no framework/database reference. Nullable reference types are enabled, formatting is checked, restore treats known NuGet vulnerability advisories as errors, and CI runs restore/build/tests for PRs to `development` and `main`.

**DI baseline:** Apply these lifetimes when each service is introduced: `DbContext`, repositories, and use cases scoped; stateless validators transient; `TimeProvider.System` singleton; the exception handler stateless/singleton. Module 1 registers `TimeProvider.System`; add `AddInfrastructure` with the scoped DbContext in Module 3 and add repositories/use cases/validators/exception handling alongside their implementations.

- [x] Create solution, project references, and `AddApplication`; register `TimeProvider.System` as singleton. Add `AddInfrastructure` and the scoped DbContext in Module 3; add other services beside their implementations.
- [x] Add `.gitignore` rules for `.vs`, `bin/obj`, test output, and the local SQLite file.
- [x] Add a `WebApplicationFactory<Program>` smoke test proving the API host starts; add SQLite override when persistence is introduced in Module 3.
- [x] Add GitHub Actions restore/format/build/test checks and run `dotnet build`; expect no project-reference cycle.

**Depends on:** None. **Estimate:** 15 min.

### Module 2: Domain Rules (test-first)

**Files:** `Domain/Entities/ShowingSlot.cs`, `Booking.cs`, `BookingHistory.cs`, `Domain/Enums/BookingStatus.cs`; matching UnitTests files.

**Acceptance:** IDs are `Guid`; propertyId is required; duration, capacity, party-size, email, and future-start bounds are enforced; booking after slot start is rejected; only Confirmed can transition; cancellation is strictly before start; Attended/NoShow are owner-only at/after start; terminal states cannot transition again. Domain rules receive a UTC `now` value; the Application layer gets it from `TimeProvider` so Domain stays clock-independent. API timestamps are normalized to UTC before reaching Domain.

- [x] Add focused failing tests for valid/invalid slot, booking, and transition cases.
- [x] Implement the smallest domain rules that pass those tests.
- [x] Run `dotnet test tests/PropertyShowing.UnitTests` (37 passed).

**Depends on:** Module 1. **Estimate:** 20 min.

### Module 3: SQLite Persistence and Seat-Safety Primitive

**Files:** `Infrastructure/Persistence/BookingDbContext.cs`, entity configurations, migrations, repository implementations; IntegrationTests persistence tests.

**Acceptance:** Persist slots/bookings/history; normalized renter email; database uniqueness for one Confirmed booking per slot/renter; conditional seat update only succeeds when capacity allows; one DbContext/connection transaction groups seat update, booking, and history. Store UTC `DateTime` values.

- [x] Add SQLite schema/migration and a temporary file-backed database test fixture.
- [x] Add tests proving the conditional update returns zero when capacity is insufficient and uniqueness rejects a duplicate active booking.
- [x] Run the focused persistence tests and migration command; expect all writes to roll back together on failure.

**Depends on:** Modules 1–2. **Estimate:** 25 min.

### Checkpoint A: Foundation

- [x] Build succeeds and Domain tests pass.
- [x] SQLite migration applies to a fresh temporary database.
- [x] User authorized proceeding with the API slices.

### Module 4: Slot Endpoints

**Files:** `Application/Slots/*`, `Api/Controllers/SlotsController.cs`, slot validators, IntegrationTests slot endpoint tests.

**Routes:** `POST /slots` (`CreateSlot`), `GET /slots` (`ListSlots`), optional `GET /slots/{slotId}` (`GetSlot`). Defaults: `page=1`, `pageSize=20`; `from` inclusive, `to` exclusive; require `Z` or explicit offsets and normalize both filters to UTC; reject `from >= to`.

**Acceptance:** Create returns `201`; include a resolvable `Location` only if the optional item GET route is implemented. List filters by property/date, sorts by UTC startsAt, returns seats remaining, enforces pageSize ≤100; missing slot returns 404 and invalid input—including offset-less timestamps—returns 400.

- [x] Add endpoint tests for create, filter/order, pagination cap, UTC offset normalization, and offset-less timestamp rejection. Optional item GET route omitted.
- [x] Implement application use cases and controller mappings.
- [x] Run slot integration tests.

**Depends on:** Module 3. **Estimate:** 20 min.

### Module 5: Booking Endpoint

**Files:** `Application/Bookings/CreateBooking*`, `Api/Controllers/BookingsController.cs`, IntegrationTests booking tests.

**Routes:** `POST /slots/{slotId}/bookings` (`CreateBooking`), optional `GET /bookings/{bookingId}` (`GetBooking`).

**Acceptance:** Validate renter email and partySize 1–6; successful booking is Confirmed and writes its initial history row in the same transaction as seat reservation; missing slot/booking returns 404; full slot and duplicate active renter return 409; concurrent bookings never oversell capacity. Create returns 201; include a resolvable `Location` only if the optional booking GET route is implemented.

- [x] Add failing API tests for bounds, full slot, duplicate renter, and parallel last-seat attempts.
- [x] Implement the transaction around the conditional seat update plus booking/history inserts; retry bounded SQLite busy errors, then return `503 Service Unavailable` if storage remains locked, with no partial writes. Optional booking GET route omitted.
- [x] Run booking integration tests against file-backed SQLite; assert confirmed party sizes never exceed capacity.

**Depends on:** Modules 3–4. **Estimate:** 25 min.

### Module 6: Transitions and History

**Files:** `Application/Bookings/TransitionBooking*`, `GetBookingHistory*`, transition/history controller actions, IntegrationTests transition tests.

**Routes:** `POST /bookings/{bookingId}/transitions` (`TransitionBooking`), `GET /bookings/{bookingId}/history` (`GetBookingHistory`).

**Acceptance:** Accept only actor values `owner` or `renter`; implement every allowed actor/state/time rule; cancellation releases seats once only; transition and append-only history row (`fromStatus`, `toStatus`, `occurredAtUtc`, `actor`, `reason`, `sequence`) commit together; initial Confirmed event is recorded with renter actor and a creation reason; invalid transitions return 409; missing booking returns 404.

- [x] Add tests for renter/owner cancellation, owner Attended/NoShow, before/at/after start boundaries, terminal states, and repeated cancellation.
- [x] Implement guarded state update, seat release, and history insert in one transaction.
- [x] Run transition/history integration tests.

**Depends on:** Modules 2–5. **Estimate:** 25 min.

### Module 7: API Errors, Logging, and Submission Readiness

**Files:** API exception handler/ProblemDetails, Serilog configuration, `README.md`; API error tests.

**Acceptance:** Application outcomes map to 400/404/409 ProblemDetails at the API boundary; the global exception handler handles unexpected exceptions as generic 500 with traceId and no internal details. Exhausted transient SQLite lock retries return 503. Serilog request logs include method/path/status/duration/correlation ID and exclude renter email, token, and request body. README covers run/tests, storage, decisions, more-time work, and AI use.

- [x] Add tests for the 400/404/409/500 response shapes, bounded SQLite lock response, and request log privacy.
- [x] Configure Serilog.AspNetCore request logging and global unexpected-exception handling.
- [x] Run `dotnet build` and `dotnet test`; document README run steps and review all required endpoints.

**Depends on:** Modules 4–6. **Estimate:** 20 min.

### Checkpoint B: Submission Review

- [ ] Required assignment routes and rules are covered.
- [ ] Concurrency, transitions, history, and HTTP error behavior pass integration tests.
- [ ] README requirements are complete; user reviews before any optional auth work.

**Timebox:** 150 minutes for module work—including the per-module focused and full available test runs—plus a protected 30-minute final verification/submission buffer (180 minutes total). Estimates below are targets, not permission to exceed the assignment limit. If the schedule slips, cut optional item GET routes and their tests first; omit `Location` headers for those POST responses if their GET routes are cut. Do not cut required booking/transition rules, the last-seat concurrency check, README, or final build/test run.

## Task List

Track module checkboxes in `tasks/todo.md`; complete and review one module at a time. Do not proceed to the next module until the user asks.

## Open Questions / Calls

- Authentication is deliberately deferred for this assignment; future production auth should use an OIDC provider with JWT Bearer validation and derive actor identity from token claims.
- Demo `actor` and renter email are not authenticated identity. README must state this limitation.
- If the evaluator requires exact endpoint count, the two item GET routes are optional; if retained, they support valid 201 Location headers.
