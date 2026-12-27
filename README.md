# Help Desk Ticket Management System

A help desk ticket management application built with ASP.NET Core. An
ASP.NET Core MVC front end (`HelpDesk.Mvc`) talks to an ASP.NET Core Web API
(`HelpDesk.Api`) over HTTP; the API persists tickets in SQL Server via Entity
Framework Core. Unit tests use xUnit and Moq.

## Architecture

```
HelpDesk.Mvc  --HttpClient-->  HelpDesk.Api  --EF Core-->  SQL Server (LocalDB by default)
   (Razor views)                  (REST API)                  HelpDeskDb.Tickets

HelpDesk.Tests  --Moq-->  TicketController (with a mocked ITicketRepository)
```

- **HelpDesk.Api** — REST API. `TicketController` delegates to
  `ITicketRepository` / `TicketRepository`, which uses `HelpDeskContext`
  (EF Core, `DbSet<Ticket>`) against SQL Server.
- **HelpDesk.Mvc** — MVC UI. `HomeController` calls `TicketService`, an
  `HttpClient` (registered with the typed-client factory) whose base address
  comes from the `ApiSettings:BaseUrl` configuration value. Delete is a
  POST form with an anti-forgery token; create/edit validate `ModelState`.
- **HelpDesk.Tests** — xUnit tests for `TicketController` with a mocked
  repository (no database required).

A ticket has: `Id`, `Title`, `Description`, `Priority`, `Status`, `RaisedBy`,
and `CreatedDate`. New tickets created through the MVC UI start with
`Status = "Open"`.

## Tech stack

| Component | Version / notes |
|---|---|
| .NET | 10.0 (`net10.0`) — .NET 10 SDK required |
| ASP.NET Core | Web API + MVC (part of .NET 10) |
| EF Core SqlServer | 10.0.10 |
| EF Core Tools | 10.0.10 (design-time, `PrivateAssets=all`) |
| `System.Security.Cryptography.Pkcs` | 10.0.16 — pinned explicitly to a patched version of this transitive dependency |
| SQL Server / LocalDB | LocalDB instance `\mssqllocaldb` by default |
| xUnit | 2.9.3 |
| xunit.runner.visualstudio | 3.1.4 |
| Microsoft.NET.Test.Sdk | 17.14.1 |
| coverlet.collector | 6.0.4 |
| Moq | 4.20.72 |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (10.0.x or later;
  `dotnet --list-sdks` should show a 10.x SDK)
- SQL Server LocalDB (ships with Visual Studio / SQL Server Express) or a
  reachable SQL Server instance
- EF Core CLI tool for database migrations:

  ```powershell
  dotnet tool install --global dotnet-ef
  ```

## Database setup

The API's committed `appsettings.json` contains a LocalDB placeholder
connection string (no real secrets); `HelpDesk.Api/appsettings.example.json`
shows the same safe default. To use a different database, override the
connection string without editing committed files, for example with an
environment variable before running the API:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=YOUR_SERVER;Database=HelpDeskDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
```

Apply the existing `InitialCreate` migration to create the database:

```powershell
dotnet ef database update --project HelpDesk.Api --startup-project HelpDesk.Api
```

This creates the `Tickets` table in the configured database (LocalDB
`HelpDeskDb` by default).

## Running the application

Start the API first, then the MVC app, either from Visual Studio / two
terminals or with `dotnet run --project ...`. Use the `https` launch profile
(the default) so the MVC app's configured API base URL matches.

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

Then open `https://localhost:7206` in a browser.

The MVC app reads the API address from `ApiSettings:BaseUrl`
(`https://localhost:7059/` in both `HelpDesk.Mvc/appsettings.json` and
`appsettings.Development.json`). If the API runs elsewhere, override it via
environment variable `ApiSettings__BaseUrl` instead of editing committed
config. Note: if you run the API with the `http` profile only, set
`ApiSettings:BaseUrl` to `http://localhost:5247/` accordingly.

Ready-made requests for every endpoint are in `HelpDesk.Api/HelpDesk.Api.http`
(Rest Client / Visual Studio HTTP file).

## API endpoints

Base route: `/api/Ticket`. There are exactly 6 endpoints:

| # | Method | Route | Description | Success | Notable errors |
|---|---|---|---|---|---|
| 1 | GET | `/api/Ticket/All` | Get all tickets | `200` + ticket array | — |
| 2 | GET | `/api/Ticket/{id}` | Get a ticket by id | `200` + ticket | `404` if not found |
| 3 | GET | `/api/Ticket/Status/{status}` | Get tickets by status (e.g. `Open`, `In Progress`, `Closed`) | `200` + ticket array | — |
| 4 | POST | `/api/Ticket` | Create a ticket | `200` (empty body) | `400` if body is null |
| 5 | PUT | `/api/Ticket/{id}` | Update a ticket | `200` (empty body) | `400` if body is null or `id` ≠ body `Id`; `404` if not found |
| 6 | DELETE | `/api/Ticket/{id}` | Delete a ticket | `200` (empty body) | `404` if not found |

Example create payload:

```json
{
  "title": "Unable to connect to VPN",
  "description": "VPN client fails with error 809 when working from home.",
  "priority": "High",
  "status": "Open",
  "raisedBy": "Karthik Polisetti",
  "createdDate": "2026-12-27T10:00:00"
}
```

## Tests

`HelpDesk.Tests/TicketControllerTests.cs` contains 6 xUnit tests covering
`TicketController` with a Moq-mocked repository (get all, get by id
found/not-found, create success/null-body, get by status):

```powershell
dotnet test --configuration Release
```

Expected result: **6 passed, 0 failed, 0 skipped**. Tests do not require a
running database or API.

CI (`.github/workflows/ci.yml`) runs on Ubuntu with .NET 10.0.x:
`dotnet restore`, `dotnet build --no-restore --configuration Release`,
`dotnet test --no-build --configuration Release`.

## RAG Documentation Evaluation

As part of the MPOnline internship, this project's documentation was used to
evaluate how accurately a Retrieval-Augmented Generation (RAG) assistant
answers grounded technical questions (10/10 in-scope) and refuses
out-of-scope or unimplemented queries without hallucinating (5/5 cleanly
refused). See [docs/rag-evaluation.md](docs/rag-evaluation.md) for the full
Q&A tables and observation report.

## Project structure

```
HelpDeskManagement.slnx
├── HelpDesk.Api/          Web API: TicketController, TicketRepository,
│                          HelpDeskContext, Migrations, appsettings.example.json
├── HelpDesk.Mvc/          MVC UI: HomeController, TicketService, Razor views
├── HelpDesk.Tests/        xUnit tests (TicketControllerTests)
├── docs/
│   └── rag-evaluation.md  RAG Q&A evaluation & observation report
├── .github/workflows/ci.yml
├── LICENSE                MIT
└── README.md
```

## License

MIT — see [LICENSE](LICENSE). Copyright (c) 2026 Karthik Polisetti.
