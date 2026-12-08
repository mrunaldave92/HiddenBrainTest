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

| Case ID | Type | Scenario | Expected result | Status | Evidence |
|---|---|---|---|---|---|
| M3-DB-001 | Persistence | Apply migrations to a fresh file-backed SQLite database. | Schema is created successfully. | PASS | `Migration_creates_the_booking_schema` |
| M3-DB-002 | Persistence | Reserve seats when capacity is insufficient. | Conditional seat update changes zero rows and never exceeds capacity. | PASS | `Conditional_seat_update_returns_zero_when_capacity_is_insufficient` |
| M3-DB-003 | Persistence | Persist a booking with mixed-case renter email. | Email is normalized; Confirmed state and initial UTC history persist. | PASS | `Booking_write_persists_normalized_email_and_initial_history_atomically` |
| M3-DB-004 | Persistence | Book a missing slot or request more seats than capacity. | Typed outcomes distinguish missing slot and full capacity; no booking persists. | PASS | `Booking_write_reports_missing_slot_or_insufficient_capacity` |
| M3-DB-005 | Persistence | Insert another active booking for the same slot and normalized renter; retry after cancellation. | Duplicate conflicts safely; extra seat reservation rolls back; inactive record does not block rebooking. | PASS | `Unique_active_booking_constraint_rolls_back_the_extra_seat_reservation` |
| M3-DB-006 | Persistence | Fail the initial history insert after reserving seats and adding booking. | Transaction rolls back seat count, booking, and history together. | PASS | `Failed_history_insert_rolls_back_seats_booking_and_history` |
| M3-DB-007 | API startup | Start the API using its configured SQLite database. | Startup applies the EF migration before serving requests. | PASS | `Api_host_applies_database_migrations_on_startup` |

Execution (Module 3): 37 unit tests and 8 integration/E2E tests passed in Release; build succeeded with 0 warnings and 0 errors. Changed-file format verification passed. The whole-solution Windows format check reports pre-existing CRLF line endings in untouched files.

## Module 4 — Slot endpoints

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M4-E2E-001 | API E2E | Create a valid slot. | 201 Created with normalized UTC data. | PASS |
| M4-E2E-002 | API E2E | Submit invalid duration, capacity, or past start. | 400 Bad Request. | PASS |
| M4-E2E-003 | API E2E | Submit equivalent timestamps with `Z` and explicit offsets. | Both normalize to the same UTC instant. | PASS |
| M4-E2E-004 | API E2E | Submit an offset-less timestamp. | 400 Bad Request. | PASS |
| M4-E2E-005 | API E2E | Filter slots by property and date range. | `from` inclusive, `to` exclusive, ordered UTC results, and seats remaining. | PASS |
| M4-E2E-006 | API E2E | Request default pagination and page size above 100. | Defaults apply; oversized page size returns 400. | PASS |
| M4-E2E-007 | API E2E | Request a missing slot using the optional item GET route. | 404 Not Found. | NOT RUN — optional route omitted |

## Module 5 — Booking endpoint

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M5-E2E-001 | API E2E | Book a slot with valid email and party size. | 201 Created; booking is Confirmed and consumes the requested seats. | PASS |
| M5-E2E-002 | API E2E | Submit invalid email or party size. | 400 Bad Request. | PASS |
| M5-E2E-003 | API E2E | Book a missing or full slot. | Missing slot returns 404; full slot returns 409. | PASS |
| M5-E2E-004 | API E2E | Create another active booking for the same slot and renter. | 409 Conflict. | PASS |
| M5-E2E-005 | API E2E | Send parallel requests competing for the last seats. | No overbooking; only requests that fit capacity succeed, remaining requests return 409. | PASS |
| M5-E2E-006 | API E2E | Read a booking using the optional booking GET route. | Existing booking returns 200; missing booking returns 404. | NOT RUN — optional route omitted |

## Module 6 — Transitions and history

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M6-E2E-001 | API E2E | Renter or owner cancels before slot start. | 200 OK; seats are released once. | PASS |
| M6-E2E-002 | API E2E | Cancel at/after start or repeat cancellation. | 409 Conflict; seats are not released again. | PASS |
| M6-E2E-003 | API E2E | Owner marks Attended or NoShow at/after start. | 200 OK and transition is recorded. | PASS |
| M6-E2E-004 | API E2E | Renter attempts Attended/NoShow, or owner attempts it before start. | 409 Conflict; state is unchanged. | PASS |
| M6-E2E-005 | API E2E | Submit an actor value outside `owner`/`renter`. | 400 Bad Request. | PASS |
| M6-E2E-006 | API E2E | Read history after creation and a transition. | Initial Confirmed event and every later event appear in order with actor, reason, and UTC time. | PASS |
| M6-E2E-007 | API E2E | Read history for a missing booking. | 404 Not Found. | PASS |
| M6-E2E-008 | API E2E | Fail the transition history insert after cancellation begins. | 500 response; seat release and booking status both roll back. | PASS |

## Module 7 — Errors, logging, and submission readiness

| Case ID | Type | Scenario | Expected result | Status |
|---|---|---|---|---|
| M7-E2E-001 | API E2E | Trigger invalid input, missing resource, and business conflict. | 400, 404, and 409 ProblemDetails responses are consistent. | PASS |
| M7-E2E-002 | API E2E | Trigger an unexpected exception. | Generic 500 ProblemDetails includes trace ID and no internal details. | PASS |
| M7-E2E-003 | API E2E | Exhaust bounded SQLite lock retries. | 503 Service Unavailable; no partial writes remain. | PASS |
| M7-LOG-001 | Logging | Submit a renter email and inspect captured request logs. | Email, tokens, credentials, and request bodies are not logged; request event includes method, path, status, elapsed, and trace ID. | PASS |
| M7-DOC-001 | Submission | Follow README run/test instructions and inspect required routes. | Steps work from a fresh checkout; AI-use and design notes are present. | PASS |

Execution (final): 37 unit and 34 integration/E2E tests passed in Release; build succeeded with 0 warnings and 0 errors. Changed C# files pass formatting verification. README startup was run; Swagger and `GET /slots` returned 200.

## Execution rule

After each module, update its rows with the latest result and evidence. Run focused tests, the full available test suite, and the build before reporting that module complete. From Module 4 onward, rerun all available API E2E cases after every module.

