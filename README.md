# Help Desk Ticket Management System

A full-stack help desk ticket management application built with ASP.NET Core (.NET 10).
An ASP.NET Core MVC front end (`HelpDesk.Mvc`) communicates over HTTP with an
ASP.NET Core Web API (`HelpDesk.Api`) through shared validated DTOs in
`HelpDesk.Contracts`. The API persists tickets and a relational audit trail via
Entity Framework Core to SQL Server (default) or optional SQLite for zero-install
demos, containers, and CI tests.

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
    │   TicketService, │      │  TicketRepository│      │  Tickets +           │
    │   CSP, Timeline) │      │  CSV Export,     │      │  TicketEvents (FK)   │
    └──────────────────┘      │  /health, OpenAPI│      └──────────────────────┘
                              └──────────────────┘

    HelpDesk.Tests  ──►  Contracts + Api + Mvc (81 xUnit unit, EF SQLite & WebApplicationFactory tests)
```

### Data Model (ER Diagram)

```mermaid
erDiagram
    Tickets ||--o{ TicketEvents : "has timeline (CASCADE DELETE)"
    Tickets {
        int Id PK
        nvarchar(200) Title
        nvarchar(4000) Description
        nvarchar(20) Priority
        nvarchar(20) Status "Indexed"
        nvarchar(100) RaisedBy
        datetime2 CreatedDate "Indexed"
    }
    TicketEvents {
        int Id PK
        int TicketId FK "Composite idx (1)"
        nvarchar(30) EventType "Created | StatusChanged | PriorityChanged | Updated | Comment"
        nvarchar(2000) Message
        nvarchar(100) Actor
        datetime2 CreatedAtUtc "Composite idx (2)"
    }
```

- **HelpDesk.Contracts** — Shared `net10.0` class library with constants
  (`TicketConstants`, `TicketEventTypes`), validated DTOs
  (`CreateTicketRequest`, `UpdateTicketRequest`, `CreateCommentRequest`,
  `TicketResponse`, `TicketEventResponse`, `TicketSummaryResponse`,
  `PagedResponse<T>`, `TicketQueryParameters`). Neither `HelpDesk.Mvc` nor
  `HelpDesk.Api` depends on the other.
- **HelpDesk.Api** — REST API with `ProblemDetails` error handling, OpenAPI
  (Development), `/health` database connectivity check, fixed-window per-IP rate
  limiting, security headers middleware, and optional constant-time `X-Api-Key`
  auth (`ApiAuth:ApiKey`, disabled when blank).
  `TicketRepository` uses `.AsNoTracking()` reads, server-assigned `Status="Open"`
  and UTC `CreatedDate`, automatic **same-transaction audit logging** into
  `TicketEvents`, single-round-trip SQL status + priority `GroupBy` summary,
  parameterized SQL search/filter/sort/pagination, and immutable `CreatedDate`.
  `TicketCsvExporter` enforces RFC-4180 quoting and CWE-1236 formula-injection
  neutralization.
- **HelpDesk.Mvc** — Strict CSP UI (no `'unsafe-inline'` scripts or styles),
  semantic HTML `<progress>` dashboard charts for Status & Priority distribution,
  SQL-backed search/filter/sort/pagination table with empty states, ticket
  Activity Timeline + Add Comment form, formula-safe CSV export button,
  anti-forgery POST forms, `TempData` banners, and graceful API outage handling.
- **HelpDesk.Tests** — 81 xUnit tests covering contracts, `TicketController`,
  real EF Core SQLite `TicketRepository` (including FK cascade delete, audit
  no-op skip, search/paging/sorting), `TicketCsvExporter` formula safety,
  `DemoDataSeeder` idempotency, `TicketService`, `HomeController`, and
  `WebApplicationFactory` end-to-end integration tests.

## Tech Stack

| Component | Version / notes |
|---|---|
| .NET | 10.0 (`net10.0`) — `TreatWarningsAsErrors=true`, `AnalysisLevel=latest` |
| EF Core SqlServer / Sqlite / Tools | 10.0.10 |
| `Microsoft.AspNetCore.OpenApi` | 10.0.10 |
| Patched transitive pins | `System.Security.Cryptography.Pkcs` 10.0.16, `Microsoft.OpenApi` 2.13.1, `SQLitePCLRaw.lib.e_sqlite3` 2.1.14 |
| SQL Server / LocalDB | LocalDB `\mssqllocaldb` by default (optional `Database:Provider=Sqlite`) |
| Containers | Multi-stage hardened Dockerfiles (`USER $APP_UID`), `docker-compose.yml` |
| Testing | xUnit 2.9.3, Moq 4.20.72, `Microsoft.AspNetCore.Mvc.Testing` 10.0.10, coverlet 6.0.4 |

## Database & Quickstart

### Option A: Docker Compose (fastest zero-install demo)

Runs both `HelpDesk.Api` (SQLite persistent volume + 12 seeded demo tickets) and
`HelpDesk.Mvc` wired together with a `/health` startup dependency:

```powershell
docker compose up --build
```

Open `http://localhost:5000` (MVC UI) and `http://localhost:5001/health` (API).

### Option B: SQL Server LocalDB (default)

Apply all 3 EF Core migrations (`InitialCreate`, `BoundTicketSchemaAndIndexes`,
`AddTicketEventsAndIndexes`):

```powershell
dotnet ef database update --project HelpDesk.Api --startup-project HelpDesk.Api
```

To populate 12 realistic demo tickets and activity logs into an **empty**
database (idempotent — does nothing if any ticket exists):

```powershell
dotnet run --project HelpDesk.Api --launch-profile https -- --SeedData:Enabled=true
```

### Option C: Local SQLite (no SQL Server required)

```powershell
$env:Database__Provider = "Sqlite"
$env:ConnectionStrings__DefaultConnection = "Data Source=helpdesk.db"
$env:SeedData__Enabled = "true"
dotnet run --project HelpDesk.Api --launch-profile https
```

### Running Locally (API + MVC)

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

Ready-made HTTP requests for every endpoint are in
[HelpDesk.Api/HelpDesk.Api.http](HelpDesk.Api/HelpDesk.Api.http).

## API Endpoints

Base route: `/api/Ticket`. All 6 original routes remain intact alongside the
additive summary, search, export, audit trail, comment, and health endpoints:

| # | Method | Route | Description | Success | Notable errors |
|---|---|---|---|---|---|
| 1 | GET | `/api/Ticket/All` | List all tickets (newest first, `AsNoTracking`) | `200` + `TicketResponse[]` | `401` if key enabled |
| 2 | GET | `/api/Ticket/{id}` | Get a ticket by id | `200` + `TicketResponse` | `404` if not found |
| 3 | GET | `/api/Ticket/Status/{status}` | Filter by status (`Open`, `In Progress`, `Closed`) | `200` + `TicketResponse[]` | `400 ProblemDetails` |
| 4 | POST | `/api/Ticket` | Create ticket + `Created` audit event in one transaction | `201 Created` + `Location` | `400 ProblemDetails` |
| 5 | PUT | `/api/Ticket/{id}` | Update ticket + diff-based audit events (`CreatedDate` immutable) | `204 No Content` | `400`, `404` |
| 6 | DELETE | `/api/Ticket/{id}` | Delete ticket (cascades to `TicketEvents`) | `204 No Content` | `404` |
| 7 | GET | `/api/Ticket/Summary` | Single-query SQL status + priority counts | `200` + `TicketSummaryResponse` | — |
| 8 | GET | `/api/Ticket/Search` | SQL `q`, `status`, `priority`, `sort`, `page`, `pageSize` (1..100) | `200` + `PagedResponse<TicketResponse>` | `400 ProblemDetails` |
| 9 | GET | `/api/Ticket/Export` | RFC-4180, formula-safe CSV export honoring active filters | `200` + `text/csv` attachment | `400 ProblemDetails` |
| 10 | GET | `/api/Ticket/{id}/Events` | Chronological audit trail & comments timeline | `200` + `TicketEventResponse[]` | `404` |
| 11 | POST | `/api/Ticket/{id}/Comments` | Add a validated comment to a ticket | `201 Created` + `TicketEventResponse` | `400`, `404` |
| 12 | GET | `/health` | Database connectivity health check (API key exempt) | `200 Healthy` | `503 Unhealthy` |

## Security Posture

- **CSV Formula Injection Neutralization (CWE-1236):** Values starting with `=`,
  `+`, `-`, `@`, `\t`, `\r`, or `\n` (including after leading whitespace) are prefixed with `'` and RFC-4180 quoted.
- **Strict CSP & Security Headers:** `X-Content-Type-Options: nosniff`,
  `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, and strict
  MVC `Content-Security-Policy` (`script-src 'self'; style-src 'self'`).
- **Rate Limiting & Auth:** Fixed-window per-IP rate limiting (default 120/min)
  plus optional constant-time `X-Api-Key` middleware (`CryptographicOperations.FixedTimeEquals`).
- **Input & Database Safety:** Parameterized EF Core LINQ queries (zero raw SQL),
  allowlisted sort keys, bounded column lengths, anti-forgery tokens on every
  MVC state-changing POST, and immutable server-assigned `CreatedDate`.

## Tests, Coverage & Payload Benchmark

```powershell
dotnet format --verify-no-changes
dotnet build --configuration Release
dotnet test --no-build --configuration Release --collect:"XPlat Code Coverage"
dotnet list package --vulnerable --include-transitive
```

- **Tests:** 81 passed, 0 failed, 0 skipped (Release, `0 warnings`, `0 errors`).
- **Formatting:** `dotnet format --verify-no-changes` exited `0`.
- **Vulnerable packages:** 0 (direct + transitive across all 4 projects).
- **Line coverage (Cobertura, 81 tests):** **48.92%** overall (1,005 / 2,054 lines; **31.85%** branch, 281 / 882) —
  `HelpDesk.Contracts` **92.59%**, `HelpDesk.Api` **50.80%**, `HelpDesk.Mvc`
  **31.27%** (includes generated EF migrations and compiled Razor view code).
- **100-ticket payload micro-benchmark (fresh SQLite DB, UTF-8 bytes):**
  - `GET /api/Ticket/All`: **31,194 bytes**
  - `GET /api/Ticket/Search?page=1&pageSize=10`: **3,238 bytes** (**89.62% reduction, 9.63× smaller**)
  - `GET /api/Ticket/Summary` (status + priority breakdown): **105 bytes** (**99.66% reduction, 297.1× smaller**)

## Troubleshooting

- **`ApiSettings:BaseUrl` startup error:** Ensure `HelpDesk.Mvc` has
  `ApiSettings:BaseUrl` configured (default `https://localhost:7059/`).
- **Running API with `http` profile:** Set `$env:ApiSettings__BaseUrl = "http://localhost:5247/"`.
- **401 Unauthorized from MVC:** Ensure `ApiAuth__ApiKey` matches in both apps
  (or leave blank in both for local demos).
- **Existing LocalDB missing `TicketEvents`:** Run
  `dotnet ef database update --project HelpDesk.Api --startup-project HelpDesk.Api`.
- **No SQL Server LocalDB:** Use Docker Compose (Option A) or SQLite (Option C).
- **HTTP-only Docker Compose warnings:** `UseHttpsRedirection`, `HTTP_PORTS`
  override, and ephemeral MVC `DataProtection-Keys` warnings are expected
  in local HTTP-only containers; terminate TLS at a reverse proxy and mount a
  key-ring volume for production.

## RAG Documentation Evaluation

See [docs/rag-evaluation.md](docs/rag-evaluation.md) for the grounded Q&A
evaluation report created against the baseline version of this project's docs.

## Project Structure

```
HelpDeskManagement.slnx
├── Directory.Build.props       Nullable, AnalysisLevel=latest, TreatWarningsAsErrors
├── .editorconfig               Formatting and analyzer rules
├── docker-compose.yml          One-command API + MVC stack with SQLite volume & seeding
├── .dockerignore               Clean container build context
├── HelpDesk.Contracts/         Shared DTOs, constants, DataAnnotations validation
├── HelpDesk.Api/               Web API, EF Core migrations, DemoDataSeeder, CSV exporter, Dockerfile
├── HelpDesk.Mvc/               MVC UI, TicketService, CSP middleware, Razor views, Dockerfile
├── HelpDesk.Tests/             81 xUnit unit, EF SQLite & WebApplicationFactory tests
├── docs/rag-evaluation.md      RAG Q&A evaluation report
└── .github/workflows/ci.yml    Format, vuln audit, build, test & coverage CI
```

## License

MIT — see [LICENSE](LICENSE). Copyright (c) 2026 Karthik Polisetti.
