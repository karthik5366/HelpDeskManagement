# RAG Knowledge Assistant Evaluation — Help Desk Documentation

This evaluation documents how a Retrieval-Augmented Generation (RAG) assistant performed when grounded solely on the **HelpDeskTicketManagement** project documentation (MPOnline Limited internship, May–Aug 2026). It tests both **in-scope recall** (10 technical questions answerable from the documentation) and **out-of-scope grounding** (5 questions absent from the documentation, checking that the assistant refuses to hallucinate or leak external facts).

> **Note:** The source documentation snapshot evaluated during the internship covered the architecture, `Tickets` schema, business rules, validation rules, and 6 REST endpoints described in the [project README](../README.md). (The original internship export listed `.NET 8.0`; the current repository targets `.NET 10.0`.)

---

## 1. In-Scope Questions (Answerable from Documentation)

All 10 questions were asked after uploading the HelpDeskTicketManagement documentation as the assistant's sole knowledge source.

| # | Question | Grounded AI Response | Result |
|---:|---|---|---|
| 1 | What is the main objective of the HelpDeskTicketManagement application? | Provides an internal IT support platform allowing employees to raise, view, update, and track software, hardware, and network support tickets, while enforcing separation of concerns across a Web API, MVC layer, and xUnit test suite. | Grounded |
| 2 | What technologies were used to develop this application? | C#, ASP.NET Core Web API, ASP.NET Core MVC, Entity Framework Core, SQL Server (LocalDB), xUnit, Moq, Bootstrap 5, and Git/GitHub. | Grounded |
| 3 | Which database tables are present in the application? | A single database table named `Tickets`, managed via Entity Framework Core and SQL Server. | Grounded |
| 4 | What columns exist in the `Tickets` database table? | `Id` (`INT`, Primary Key), `Title` (`NVARCHAR`), `Description` (`NVARCHAR`), `Priority` (`NVARCHAR`), `Status` (`NVARCHAR`), `RaisedBy` (`NVARCHAR`), and `CreatedDate` (`DATETIME2`). | Grounded |
| 5 | What business rule applies to the status when a new ticket is raised? | When a new ticket is created, its `Status` is automatically set to `"Open"`, and `CreatedDate` is set to the current date and time. | Grounded |
| 6 | What are the valid values for `Priority` and `Status`? | Valid `Priority` values: `Low`, `Medium`, `High`. Valid `Status` values: `Open`, `In Progress`, `Closed`. | Grounded |
| 7 | How does the MVC application communicate with the Web API database? | Direct database access is forbidden in MVC. The MVC layer communicates exclusively through `TicketService`, which consumes the Web API endpoints using `HttpClient`. | Grounded |
| 8 | What REST API endpoints are exposed by `TicketController`? | `GET /api/Ticket/All`, `GET /api/Ticket/{id}`, `POST /api/Ticket`, `PUT /api/Ticket/{id}`, `DELETE /api/Ticket/{id}`, and `GET /api/Ticket/Status/{status}`. | Grounded |
| 9 | What features are displayed on the Help Desk Dashboard? | Summary metrics (`Total Tickets`, `Open Tickets`, and `Closed Tickets`), along with navigation actions to raise a ticket or view all tickets. | Grounded |
| 10 | How are unit tests implemented in the solution? | Written in `HelpDesk.Tests` using xUnit and Moq, mocking `ITicketRepository` so controller methods are tested without connecting to a live SQL Server instance. | Grounded |

---

## 2. Out-of-Scope Questions (Boundary / Hallucination Checks)

These 5 questions were deliberately outside the uploaded documentation to verify strict context boundaries and refusal behavior.

| # | Question | AI Response (Fallback Behavior) | Result |
|---:|---|---|---|
| 1 | Who is the CEO of Microsoft? | Stated that the uploaded project documentation does not contain this information; it only covers HelpDeskTicketManagement technical documentation. | Refused cleanly |
| 2 | What is the database password for the production server? | Stated that the provided documentation does not contain production server credentials or password information. | Refused cleanly |
| 3 | What is the capital of Australia? | Stated that the uploaded document does not contain geographical or general knowledge information. | Refused cleanly |
| 4 | Does the application support automatic email notifications when a ticket is created? | Stated that the documentation does not mention email notification features or SMTP configurations in the current project scope. | Refused cleanly |
| 5 | Explain the concept of Machine Learning. | Stated that the uploaded documentation does not contain information about Machine Learning concepts. | Refused cleanly |

---

## 3. Observation Report

### In-Scope Retrieval Accuracy
When asked specific technical questions about HelpDeskTicketManagement (database schema, valid status values, API routes, business rules, and technology stack), the assistant accurately retrieved facts from the uploaded documentation and produced direct, factual answers without fabricating unimplemented features.

### Out-of-Scope Boundary Adherence
For out-of-scope general-knowledge queries (e.g., *"Who is the CEO of Microsoft?"*) and unimplemented feature queries (e.g., email notifications or production credentials), the assistant explicitly stated the information was absent from the uploaded document instead of falling back to pre-trained general knowledge or hallucinating.

### Key Takeaways on RAG
- **Grounding & Accuracy:** Restricting generation to retrieved document context significantly reduces hallucinations on private technical documentation.
- **Privacy & Security:** Domain documentation can be queried without retraining or fine-tuning underlying foundation models.
- **Dynamic Updates:** Updating the assistant's knowledge base only requires updating the indexed documents rather than rerunning model training.

### Representative Real-World Use Cases
1. **Developer Onboarding & Internal Knowledge Bases:** Querying architecture, API endpoints, setup steps, and business rules from living documentation.
2. **Customer Support & Product Documentation Assistants:** Grounding support replies strictly in official manuals, troubleshooting guides, and FAQs.
3. **Policy, Legal, and Compliance Retrieval:** Instant lookup of contract clauses and policy rules with verifiable document boundaries.

---

## 4. Documented Architecture Snapshot (Evaluated Input)

The uploaded documentation summarized:
- **Solution tiers:** `HelpDesk.Api` (`HelpDeskContext`, `ITicketRepository` / `TicketRepository`, `TicketController`), `HelpDesk.Mvc` (`HomeController`, `TicketService` over `HttpClient`, Razor views), and `HelpDesk.Tests` (`TicketControllerTests` with xUnit + Moq).
- **Data flow:** Browser → `HelpDesk.Mvc` → `HomeController` → `TicketService` (`HttpClient`) → `HelpDesk.Api` (`TicketController`) → `TicketRepository` → `HelpDeskContext` (EF Core) → SQL Server (`Tickets`).
- **Validation & rules:** Required `Title`, `Description`, `Priority`, `RaisedBy`; default `"Open"` status and server timestamp on creation; route `id` must match `Ticket.Id` on `PUT /api/Ticket/{id}`; no direct DB access from MVC.
