# Property Showing Booking API — Module Checklist

- [x] Module 1 — Solution foundation (`net8.0`, project references, build)
- [x] Module 2 — Domain rules and unit tests
- [x] Module 3 — SQLite schema, migrations, and seat-safety primitive
- [x] Checkpoint A — Foundation reviewed and API work authorized
- [x] Module 4 — Slot create/list endpoints (optional item GET omitted)
- [x] Module 5 — Booking endpoint and concurrent-capacity tests (optional booking GET omitted)
- [x] Module 6 — Transitions and booking history
- [x] Module 7 — ProblemDetails, Serilog, README, final checks
- [ ] Checkpoint B — Review complete submission before optional auth

**Execution rule:** One module per user instruction. Add focused tests, implement only that module, run focused tests plus the full available unit/integration/API E2E suite and build, report results, then wait for the next instruction. Before Module 4, API E2E scenarios do not exist yet; run all available unit and persistence checks. From Module 4 onward, rerun the full growing API E2E suite after every module.
