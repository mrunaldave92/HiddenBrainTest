# Property Showing Booking API

A .NET 8 ASP.NET Core API for creating property showing slots, booking seats, and recording booking transitions.

## Run

```powershell
dotnet restore PropertyShowing.sln
dotnet run --project src/PropertyShowing.Api
```

In Development, OpenAPI is available at `/swagger`. On startup, the API creates `src/PropertyShowing.Api/App_Data/` and applies EF Core migrations. The SQLite database is `src/PropertyShowing.Api/App_Data/property-showing.db`; local database files are ignored by Git.

## Routes

| Method | Route | Name | Result |
|---|---|---|---|
| `POST` | `/slots` | `CreateSlot` | Create a slot; `201 Created` |
| `GET` | `/slots` | `ListSlots` | Filter and page slots; `200 OK` |
| `POST` | `/slots/{slotId}/bookings` | `CreateBooking` | Book seats; `201 Created` |
| `POST` | `/bookings/{bookingId}/transitions` | `TransitionBooking` | Cancel or record attendance; `200 OK` |
| `GET` | `/bookings/{bookingId}/history` | `GetBookingHistory` | Read ordered history; `200 OK` |

Optional item GET routes are omitted. Slot timestamps must include `Z` or an explicit UTC offset. Slot listing accepts `propertyId`, `from` (inclusive), `to` (exclusive), `page` (default `1`), and `pageSize` (default `20`, maximum `100`).

Expected errors use ProblemDetails: `400` invalid input, `404` missing resource, `409` business conflict, and `503` after bounded SQLite lock retries. Unexpected exceptions return a generic `500` ProblemDetails response with a trace ID.

## Rules and design

- Clean Architecture projects are under `src/`: Domain, Application, Infrastructure, and API.
- EF Core migrations live in Infrastructure. File-backed SQLite integration tests use isolated temporary databases.
- Conditional seat updates and database uniqueness protect capacity and active renter/slot pairs. Booking, seat reservation, and initial history are transactional.
- Domain rules validate slot duration/capacity/start, party size, normalized email, actor, transition time, and final states.
- Authentication is outside this take-home scope. `actor` is demo input, not verified identity; do not expose this API publicly as an authenticated service.
- Serilog request events include method, path, status, elapsed time, and trace ID. Request bodies and renter email are not included.

## Verify

```powershell
dotnet test PropertyShowing.sln --configuration Release
dotnet build PropertyShowing.sln --configuration Release
```

`tests/TEST-CASES.md` records executable scenarios and their latest pass/fail status.

## If more time were available

Add identity through an OIDC provider, authorization from trusted claims, deployment-specific SQLite backup/restore or a managed relational database, and load tests beyond the deterministic concurrent booking scenario. Keep the local demo `actor` field out of any production authorization decision.

## AI assistance

OpenAI Codex was used to help plan and implement the API and draft tests/documentation. The author reviewed the changes and ran the documented build and test commands.
