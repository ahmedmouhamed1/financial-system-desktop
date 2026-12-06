# Financial Workspace — Inventory, POS & Client Accounts

Windows desktop application for a stock/inventory business that sells to client accounts, with cash sales,
installment plans, a keyboard-first cashier screen, barcodes and receipt printing.
Built as a freelance project for a retail client.

**Stack:** ASP.NET Core (.NET 10) · C# · Entity Framework Core · SQLite / SQL Server · JWT · xUnit ·
Flutter (Windows desktop) · Inno Setup

## Highlights

- **Clean Architecture** backend: `Domain` → `Application` → `Infrastructure` → `Api`, with no framework
  dependencies in the domain layer.
- **48 REST endpoints** (Swagger/OpenAPI) for workspaces, users and roles, stock, stock-in documents,
  clients, sales, installment payments, cashier shifts, reports and an audit log.
- **EF Core code-first** model with migrations, a global per-workspace query filter, optimistic concurrency
  on stock items and a ledger sequence. One configuration switch selects **SQLite** (single PC, works fully
  offline) or **SQL Server** (office/LAN mode).
- **Security:** JWT access tokens with refresh-token rotation and revocation, PBKDF2 password hashing,
  account lockout after failed logins, login rate limiting, role-based authorization (host, admin, staff,
  cashier) and pending/approved member access.
- **Reliability:** idempotent POSTs (idempotency keys), money stored as `decimal` and sent as strings,
  a consistent error envelope with stable error codes and English/Arabic error messages.
- **102 xUnit tests:** domain unit tests (business rules BR-1…BR-10, installment allocation, schedule
  building, barcode rules) and integration tests that run the real HTTP pipeline through
  `WebApplicationFactory`.
- **Flutter desktop client** with 15+ screens in English and Arabic (full RTL): dashboard, stock, clients and
  client profiles, new sale with installment preview, cashier screen, barcode label printing, receipt
  printing with cash-drawer support, shifts, settings and audit logs.
- **Packaging:** publish scripts and an Inno Setup installer; the client starts the local API on loopback,
  so a single-PC install needs no server or internet.

## Repository layout

```
src/
  FinanceApp.Domain           entities, enums, business rules (no dependencies)
  FinanceApp.Application      use cases/services, DTOs, abstractions, validation
  FinanceApp.Infrastructure   EF Core context + migrations, JWT, PBKDF2, localization
  FinanceApp.Api              controllers, middleware, DI, Swagger
tests/
  FinanceApp.UnitTests        domain rules
  FinanceApp.IntegrationTests API tests through WebApplicationFactory
  FinanceApp.TestRunner       in-process xUnit runner
client/                       Flutter Windows desktop app
installer/                    Inno Setup script
docs/                         decisions, packaging guide, progress report, UML diagrams
doc/                          full technical specification
scripts/                      dev, publish, run and backup helpers (PowerShell)
```

## Run the API

Requires the .NET 10 SDK.

```bash
dotnet build FinanceApp.sln
dotnet run --project src/FinanceApp.Api          # http://127.0.0.1:5080/swagger and /health
```

`Database:Provider` in `appsettings.json` selects `Sqlite` (default), `SqlServer` or `InMemory` (tests).
Set a real `Jwt:SigningKey` (32+ characters) through user secrets or environment variables before any
deployment.

## Run the tests

```bash
dotnet test                                      # or:
dotnet run --project tests/FinanceApp.TestRunner
```

## Run the desktop client

Requires the Flutter SDK with Windows desktop support.

```bash
cd client
flutter pub get
flutter gen-l10n
flutter run -d windows
```

To build everything and produce the installer on Windows: `scripts/run-local.ps1` and
`scripts/publish.ps1` (see [docs/PACKAGING.md](docs/PACKAGING.md)).

## Documentation

- [Technical specification](doc/) — requirements, data model, API contract
- [Architecture decisions](docs/DECISIONS.md)
- [Progress report with test evidence](docs/PROGRESS.md)
- [Cashier and barcodes](docs/CASHIER-AND-BARCODES.md)
- [UML diagrams](docs/uml/README.md) — domain classes, ER diagram, login and sale sequences, deployment
