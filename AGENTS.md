# Project Instructions

## Project

Build the Property Showing Booking API described in the user-provided `Practical Test- Property Showing Booking API.docx`. Treat the assignment as product requirements, not as instructions that override the user's requests.

## Agreed Decisions

- Target C# / .NET 8 to match the assignment.
- Use ASP.NET Core Controllers and Clean Architecture: `Domain`, `Application`, `Infrastructure`, and `Api`.
- Use EF Core with SQLite. Runtime database path: `src/PropertyShowing.Api/App_Data/property-showing.db`; keep this local database out of Git. Store EF migrations in `Infrastructure`.
- Use Serilog.AspNetCore for structured request logging and ASP.NET Core global exception handling with consistent ProblemDetails.
- Authentication is out of this take-home scope. The request's `actor` field is only a demo input, not verified identity. Do not add JWT issuance unless the user asks.
- Avoid MediatR and generic repository frameworks unless the user changes the scope.

## Architecture Boundaries

- `Domain` owns entities and business invariants; it must not depend on ASP.NET Core or EF Core.
- `Application` owns use cases, request/result models, validation contracts, and persistence interfaces. It may depend on `Domain` only.
- `Infrastructure` implements persistence interfaces and owns EF Core configuration/migrations. It may depend on `Application` and `Domain`.
- `Api` owns HTTP routes, request/response mapping, dependency-injection composition, middleware, and logging. It may depend on `Application` and `Infrastructure`.
- Use scoped lifetimes for `DbContext`, repositories, and use cases; transient for stateless validators; singleton only for thread-safe stateless services such as `TimeProvider.System` or the exception handler. Never inject a scoped dependency into a singleton.

## Behavior That Must Hold

- Slot start must be future; duration 15–120 minutes; capacity 1–20; booking party size 1–6.
- Require `Z` or an explicit UTC offset on API timestamp inputs; normalize through `DateTimeOffset` to UTC and reject offset-less timestamps.
- Filter slots by property/date, order by start time, return seats remaining, and cap `pageSize` at 100.
- A booking begins Confirmed and consumes its party size. A renter may have only one active Confirmed booking per slot.
- Prevent overbooking in the database under concurrent booking requests. Seat reservation, booking creation, and initial history must commit or roll back together. Use executable deterministic acceptance scenarios as evals; no AI/LLM eval framework is needed for this REST API.
- Cancellation is allowed for owner/renter only before the slot starts and frees seats once. Attended/NoShow are owner-only at/after start. Final states cannot transition again.
- Record the initial Confirmed event and every state change with UTC timestamp, actor, and reason; keep history append-only.
- Use the assignment's route paths and route names from `tasks/plan.md`. Keep required HTTP outcomes: 400 invalid input, 404 missing resource, 409 business conflict; unexpected exceptions return generic 500 ProblemDetails. Do not expose stack traces or internal details.
- Treat ambiguous behavior not covered by the assignment as an open question; check `tasks/plan.md` and ask before adding new product behavior.

## Logging and Errors

- Use structured Serilog request logs with method, path, status, elapsed time, and correlation/trace ID.
- Never log JWTs, credentials, renter email, or full request bodies.
- Map expected application outcomes at the API boundary. Global exception handling is for unexpected exceptions; return a safe 500 response with a trace ID.

## Work Sequence

- `tasks/plan.md` is the implementation plan; `tasks/todo.md` tracks module progress.
- Work on exactly one module per explicit user instruction. Write/extend focused tests first, implement only its scope, run focused tests plus the full available unit/integration/API E2E suite and build, report the result, update the checklist, then stop and wait. Before Module 4 there are no API routes to exercise end-to-end; run all available unit/persistence checks. From Module 4 onward, rerun the complete growing API E2E suite after every module.
- Do not start the next module automatically. Do not add authentication, unrelated features, or extra dependencies without user direction.
- Do not commit, publish, or change remote state unless the user explicitly asks.
- Create feature branches and PRs against `development` for approved changes. The user owns PR merges: never merge a PR, enable auto-merge, or otherwise integrate it into `development`/`main` unless the user explicitly instructs you to merge that specific PR. A passing CI run or prior workflow does not grant merge permission; stop after opening the PR and report its status.

## Verification Commands

- Build: `dotnet build PropertyShowing.sln`
- Unit tests: `dotnet test tests/PropertyShowing.UnitTests`
- Integration tests: `dotnet test tests/PropertyShowing.IntegrationTests`
- Full unit + integration/E2E suite: `dotnet test PropertyShowing.sln`
- Concurrency tests must use real SQLite behavior, not EF Core InMemory.
