# Help Desk Ticket Management System

A help desk ticket management application built with ASP.NET Core (.NET 10).
An ASP.NET Core MVC front end (`HelpDesk.Mvc`) communicates over HTTP with an
ASP.NET Core Web API (`HelpDesk.Api`) through shared validated DTOs in
`HelpDesk.Contracts`. The API persists tickets via Entity Framework Core to
SQL Server (default) or optional SQLite for zero-install demos and CI tests.

## Architecture

```
                 ┌────────────────────┐
                 │ HelpDesk.Contracts │
                 │  (DTOs, Constants, │
                 │   DataAnnotations) │
                 └─────────┬──────────┘
              ┌────────────┴────────────┐
              ▼                         ▼
    ┌──────────────────┐      ┌──────────────────┐      ┌──────────────────────┐
    │   HelpDesk.Mvc   │─HTTP─►   HelpDesk.Api   │─EF──►│ SQL Server (LocalDB) │
    │  (Razor views,   │      │ (REST API,       │ Core │   or SQLite (opt.)   │
    │   TicketService) │      │  TicketRepository│      │  HelpDeskDb.Tickets  │
    └──────────────────┘      │  /health, OpenAPI│      └──────────────────────┘
                              └──────────────────┘

    HelpDesk.Tests  ──►  Contracts + Api + Mvc (unit, EF SQLite & WebApplicationFactory)
```

- **HelpDesk.Contracts** — Shared `net10.0` class library containing
  `TicketConstants` (allowed priorities/statuses, column max-length bounds,
  header constant) and validated DTOs (`CreateTicketRequest`,
  `UpdateTicketRequest`, `TicketResponse`, `TicketSummaryResponse`). Neither
  `HelpDesk.Mvc` nor `HelpDesk.Api` depends on the other.
- **HelpDesk.Api** — REST API with `ProblemDetails` error handling,
  OpenAPI (Development), `/health` database connectivity check, fixed-window
  per-IP rate limiting, security headers middleware, and optional constant-time
  `X-Api-Key` authentication (`ApiAuth:ApiKey`, disabled when blank).
  `TicketRepository` uses `AsNoTracking` sorted reads, server-assigned
  `Status = "Open"` and UTC `CreatedDate`, SQL `GroupBy` summary counts,
  immutable `CreatedDate` on updates, and single-round-trip `bool`
  update/delete handling with `DbUpdateConcurrencyException` protection.
- **HelpDesk.Mvc** — MVC UI with strict CSP (no `'unsafe-inline'` scripts),
  unobtrusive JS in `wwwroot/js/site.js`, anti-forgery POST deletes,
  client + server validation, `TempData` success/error banners, `Uri.EscapeDataString`
  status filter encoding, 10s `HttpClient` timeout, automatic `X-Api-Key`
  forwarding when configured, and graceful API outage handling.
- **HelpDesk.Tests** — 52 xUnit tests covering contracts validation,
  `TicketController`, real EF Core SQLite `TicketRepository`, mocked
  `HttpMessageHandler` `TicketService`, `HomeController`, and end-to-end
  `WebApplicationFactory` integration tests.

## Tech stack

| Component | Version / notes |
|---|---|
| .NET | 10.0 (`net10.0`) — `TreatWarningsAsErrors=true`, `AnalysisLevel=latest` |
| EF Core SqlServer / Sqlite / Tools | 10.0.10 |
| `Microsoft.AspNetCore.OpenApi` | 10.0.10 |
| Patched transitive pins | `System.Security.Cryptography.Pkcs` 10.0.16, `Microsoft.OpenApi` 2.13.1, `SQLitePCLRaw.lib.e_sqlite3` 2.1.14 |
| SQL Server / LocalDB | LocalDB `\mssqllocaldb` by default (optional `Database:Provider=Sqlite`) |
| Testing | xUnit 2.9.3, Moq 4.20.72, `Microsoft.AspNetCore.Mvc.Testing` 10.0.10, coverlet 6.0.4 |

## Database setup

### Option A: SQL Server LocalDB (default)

Apply the EF Core migrations (`InitialCreate` + `BoundTicketSchemaAndIndexes`):

```powershell
dotnet ef database update --project HelpDesk.Api --startup-project HelpDesk.Api
```

The schema enforces bounded `nvarchar` lengths matching `TicketConstants`
(`Title` 200, `Description` 4000, `Priority` 20, `Status` 20, `RaisedBy` 100)
and non-clustered indexes on `Status` and `CreatedDate`.

### Option B: Zero-install SQLite (local demo / Linux / macOS)

```powershell
$env:Database__Provider = "Sqlite"
$env:ConnectionStrings__DefaultConnection = "Data Source=helpdesk.db"
dotnet run --project HelpDesk.Api --launch-profile https
```

When `Database:Provider` is `Sqlite`, the API calls `EnsureCreated()` on startup
so no SQL Server installation is required.

## Running the application

| App | `https` profile (default) | `http` profile |
|---|---|---|
| HelpDesk.Api | `https://localhost:7059` | `http://localhost:5247` |
| HelpDesk.Mvc | `https://localhost:7206` | `http://localhost:5233` |

```powershell
# Terminal 1 — API
dotnet run --project HelpDesk.Api --launch-profile https

# Terminal 2 — MVC UI
dotnet run --project HelpDesk.Mvc --launch-profile https
```

Open `https://localhost:7206` in a browser. Ready-made HTTP requests for every
endpoint are in [HelpDesk.Api/HelpDesk.Api.http](HelpDesk.Api/HelpDesk.Api.http).

### Optional API key authentication

For zero-friction local demos, API key auth is **disabled by default**
(`ApiAuth:ApiKey` is blank). To enable constant-time `X-Api-Key` enforcement
(`CryptographicOperations.FixedTimeEquals`), set the same key in both apps:

```powershell
$env:ApiAuth__ApiKey = "your-shared-secret"
```

`/health` is always exempt from API key checks.

## API endpoints

Base route: `/api/Ticket`. The original 6 routes remain intact alongside the
additive `/Summary` and `/health` endpoints:

| # | Method | Route | Description | Success | Notable errors |
|---|---|---|---|---|---|
| 1 | GET | `/api/Ticket/All` | List all tickets (newest first, `AsNoTracking`) | `200` + `TicketResponse[]` | `401` if key enabled |
| 2 | GET | `/api/Ticket/{id}` | Get a ticket by id | `200` + `TicketResponse` | `404` if not found |
| 3 | GET | `/api/Ticket/Status/{status}` | Filter by status (`Open`, `In Progress`, `Closed`) | `200` + `TicketResponse[]` | `400 ProblemDetails` if invalid status |
| 4 | POST | `/api/Ticket` | Create ticket (server assigns `Status="Open"` & UTC `CreatedDate`) | `201 Created` + `Location` + `TicketResponse` | `400 ProblemDetails` on validation failure |
| 5 | PUT | `/api/Ticket/{id}` | Update ticket (`CreatedDate` stays immutable) | `204 No Content` | `400` on invalid/id mismatch; `404` if missing |
| 6 | DELETE | `/api/Ticket/{id}` | Delete ticket | `204 No Content` | `404` if missing |
| 7 | GET | `/api/Ticket/Summary` | SQL-aggregated counts (`total`, `open`, `inProgress`, `closed`) | `200` + `TicketSummaryResponse` | — |
| 8 | GET | `/health` | Database connectivity health check | `200 Healthy` | `503 Unhealthy` |

## Security posture

- Security headers on API & MVC (`X-Content-Type-Options: nosniff`,
  `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`) plus strict
  MVC `Content-Security-Policy` with zero `'unsafe-inline'` scripts.
- Fixed-window per-IP rate limiting (default 120 req/min, configurable via
  `RateLimiting:PermitLimit` and `RateLimiting:WindowSeconds`).
- Optional constant-time `X-Api-Key` middleware (never logs raw keys).
- HSTS (non-Development), `ProblemDetails` exception handling, anti-forgery
  tokens on all MVC state-changing POST forms, and URL-encoded status filters.

## Tests, coverage & micro-benchmark

```powershell
dotnet format --verify-no-changes
dotnet build --configuration Release
dotnet test --no-build --configuration Release --collect:"XPlat Code Coverage"
```

- **Tests:** 52 passed, 0 failed, 0 skipped (Release, `0 warnings`, `0 errors`).
- **Vulnerable packages:** 0 (verified via `dotnet list package --vulnerable --include-transitive`).
- **Coverage (Cobertura):** 41.72% line overall (`HelpDesk.Contracts` 88.46%,
  `HelpDesk.Api` 39.68%, `HelpDesk.Mvc` 39.06%; excludes generated migrations
  and Razor view output).
- **Dashboard payload micro-benchmark (100 tickets):**
  - Before (`GET /api/Ticket/All`): **34,115 bytes**
  - After (`GET /api/Ticket/Summary`): **51 bytes** (**99.85% reduction, 668.9× smaller**)
- **Round-trips:** MVC `Edit`/`Delete` POSTs reduced from 2 → 1 HTTP call;
  API `PUT`/`DELETE` reduced from 2 reads + 1 write → 1 read + 1 write.

## Troubleshooting

- **`ApiSettings:BaseUrl` startup error:** Ensure `HelpDesk.Mvc` can read
  `ApiSettings:BaseUrl` (default `https://localhost:7059/`).
- **Running API with `http` profile:** Set `$env:ApiSettings__BaseUrl = "http://localhost:5247/"`.
- **No SQL Server LocalDB:** Use the SQLite quickstart above.
- **401 Unauthorized from MVC:** Ensure `ApiAuth__ApiKey` matches in both
  `HelpDesk.Api` and `HelpDesk.Mvc` (or leave blank in both for local demos).

## RAG Documentation Evaluation

See [docs/rag-evaluation.md](docs/rag-evaluation.md) for the grounded Q&A
evaluation report created against the baseline version of this project's docs.

## Project structure

```
HelpDeskManagement.slnx
├── Directory.Build.props       Nullable, AnalysisLevel=latest, TreatWarningsAsErrors
├── .editorconfig               Formatting and analyzer rules
├── HelpDesk.Contracts/         Shared DTOs, constants, DataAnnotations validation
├── HelpDesk.Api/               Web API, EF Core context/migrations, middleware, /health
├── HelpDesk.Mvc/               MVC UI, TicketService, CSP middleware, Razor views
├── HelpDesk.Tests/             52 xUnit unit, EF SQLite & WebApplicationFactory tests
├── docs/rag-evaluation.md      RAG Q&A evaluation report
└── .github/workflows/ci.yml    Format, vuln audit, build, test & coverage CI
```

## License

MIT — see [LICENSE](LICENSE). Copyright (c) 2026 Karthik Polisetti.
