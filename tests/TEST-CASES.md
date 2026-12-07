# Property Showing Booking API Test Cases

This file is the examiner-facing record of what has been tested and what remains planned. Statuses reflect the latest verified run on **2026-12-08**.

## Status meanings

| Status | Meaning |
|---|---|
| PASS | The test was executed and its assertions passed. |
| FAIL | The test was executed and its assertions failed. |
| NOT RUN | The module or test case has not been implemented or executed yet. |

## Module 1 — Solution foundation

| Case ID | Type | Scenario | Expected result | Status | Evidence |
|---|---|---|---|---|---|
| M1-E2E-001 | API smoke E2E | Start the API with `WebApplicationFactory` and request an unknown route. | Host starts; response is 404. | PASS | `ApiHostSmokeTests.Api_host_starts_and_unknown_route_returns_not_found` |
| M1-QG-001 | Quality gate | Verify solution formatting. | `dotnet format PropertyShowing.sln --verify-no-changes --no-restore` succeeds. | PASS | Local .NET 8 run |
| M1-QG-002 | Quality gate | Build all six projects in Release. | Build succeeds with zero warnings and zero errors. | PASS | `dotnet build PropertyShowing.sln --configuration Release --no-restore` |
| M1-QG-003 | Dependency audit | Scan direct and transitive NuGet packages for known vulnerabilities. | No vulnerable packages are reported; restore treats NU1901–NU1904 as errors. | PASS | `dotnet list PropertyShowing.sln package --vulnerable --include-transitive` |
| M1-QG-004 | GitHub CI | Run restore, formatting, build, and tests on the pull request. | All CI steps succeed. | PASS | [GitHub Actions run](https://github.com/mrunaldave92/HiddenBrainTest/actions/runs/47897167868) |
| M1-QG-005 | Unit tests | Run the available unit-test project. | All 37 domain unit tests pass. | PASS | Module 2 full test run |

## Module 2 - Domain rules

| Case ID | Type | Scenario | Expected result | Status | Evidence |
|---|---|---|---|---|---|
| M2-UNIT-001 | Unit | Validate slot duration, capacity, future start, UTC normalization, and seat bounds. | Inclusive bounds pass; invalid bounds and over-capacity reservation are rejected. | PASS | ShowingSlotTests |
| M2-UNIT-002 | Unit | Validate party size and renter email. | Party size 1-6 and valid email pass; invalid values are rejected; email is normalized. | PASS | BookingTests.Create_* |
| M2-UNIT-003 | Unit | Validate booking and transition actor/time rules. | Booking before start succeeds; at/after start fails. Cancellation is before-start only; owner attendance succeeds at/after start. | PASS | BookingTests.TransitionTo_* |
| M2-UNIT-004 | Unit | Attempt transitions from terminal states. | Cancelled, Attended, and NoShow cannot transition again. | PASS | BookingTests.TransitionTo_rejects_transitions_from_terminal_states |

Execution: 37 unit tests passed; the full solution suite passed (37 unit tests + 1 API smoke E2E test). Release build succeeded with 0 warnings and 0 errors. Module 2 file formatting verification passed.

## Module 3 — SQLite persistence and seat safety

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M3-DB-001 | Persistence | Apply migrations to a fresh file-backed SQLite database. | Schema is created successfully. | NOT RUN |
| M3-DB-002 | Persistence | Reserve seats when capacity is insufficient. | Conditional seat update changes zero rows. | NOT RUN |
| M3-DB-003 | Persistence | Insert a second active booking for the same slot and normalized renter. | Database uniqueness constraint rejects it. | NOT RUN |
| M3-DB-004 | Persistence | Fail one write within the seat/booking/history transaction. | All writes roll back; no partial booking remains. | NOT RUN |

## Module 4 — Slot endpoints

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M4-E2E-001 | API E2E | Create a valid slot. | 201 Created; `Location` resolves if the optional slot GET route is included. | NOT RUN |
| M4-E2E-002 | API E2E | Submit invalid duration, capacity, or a non-future start. | 400 Bad Request. | NOT RUN |
| M4-E2E-003 | API E2E | Submit equivalent timestamps with `Z` and explicit offsets. | Both normalize to the same UTC instant. | NOT RUN |
| M4-E2E-004 | API E2E | Submit an offset-less timestamp. | 400 Bad Request. | NOT RUN |
| M4-E2E-005 | API E2E | Filter slots by property and date range. | `from` is inclusive, `to` is exclusive, results sort by UTC start time, and seats remaining are correct. | NOT RUN |
| M4-E2E-006 | API E2E | Request default pagination and a page size above 100. | Defaults are applied; oversized page size is rejected with 400. | NOT RUN |
| M4-E2E-007 | API E2E | Request a missing slot using the optional item GET route. | 404 Not Found. | NOT RUN |

## Module 5 — Booking endpoint

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M5-E2E-001 | API E2E | Book a slot with valid email and party size. | 201 Created; booking is Confirmed and consumes the requested seats. | NOT RUN |
| M5-E2E-002 | API E2E | Submit invalid email or party size. | 400 Bad Request. | NOT RUN |
| M5-E2E-003 | API E2E | Book a missing or full slot. | Missing slot returns 404; full slot returns 409. | NOT RUN |
| M5-E2E-004 | API E2E | Create another active booking for the same slot and renter. | 409 Conflict. | NOT RUN |
| M5-E2E-005 | API E2E | Send parallel requests competing for the last seats. | No overbooking; only requests that fit capacity succeed, remaining requests return 409. | NOT RUN |
| M5-E2E-006 | API E2E | Read a booking using the optional booking GET route. | Existing booking returns 200; missing booking returns 404. | NOT RUN |

## Module 6 — Transitions and history

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M6-E2E-001 | API E2E | Renter or owner cancels before slot start. | 200 OK; seats are released once. | NOT RUN |
| M6-E2E-002 | API E2E | Cancel at/after start or repeat cancellation. | 409 Conflict; seats are not released again. | NOT RUN |
| M6-E2E-003 | API E2E | Owner marks Attended or NoShow at/after start. | 200 OK and transition is recorded. | NOT RUN |
| M6-E2E-004 | API E2E | Renter attempts Attended/NoShow, or owner attempts it before start. | 409 Conflict; state is unchanged. | NOT RUN |
| M6-E2E-005 | API E2E | Submit an actor value outside `owner`/`renter`. | 400 Bad Request. | NOT RUN |
| M6-E2E-006 | API E2E | Read history after creation and a transition. | Initial Confirmed event and every later event appear in order with actor, reason, and UTC time. | NOT RUN |
| M6-E2E-007 | API E2E | Read history for a missing booking. | 404 Not Found. | NOT RUN |

## Module 7 — Errors, logging, and submission readiness

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M7-E2E-001 | API E2E | Trigger invalid input, missing resource, and business conflict. | 400, 404, and 409 ProblemDetails responses are consistent. | NOT RUN |
| M7-E2E-002 | API E2E | Trigger an unexpected exception. | Generic 500 ProblemDetails includes trace ID and no internal details. | NOT RUN |
| M7-E2E-003 | API E2E | Exhaust bounded SQLite lock retries. | 503 Service Unavailable; no partial writes remain. | NOT RUN |
| M7-LOG-001 | Logging | Submit a renter email and inspect captured request logs. | Email, tokens, credentials, and request bodies are not logged. | NOT RUN |
| M7-DOC-001 | Submission | Follow README run/test instructions and inspect required routes. | Steps work from a fresh checkout; AI-use and design notes are present. | NOT RUN |

## Execution rule

After each module, update its rows with the latest result and evidence. Run focused tests, the full available test suite, and the build before reporting that module complete. From Module 4 onward, rerun all available API E2E cases after every module.

