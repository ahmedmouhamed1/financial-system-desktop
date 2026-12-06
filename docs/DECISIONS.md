# Environment decisions and deviations

This file records every place where the implementation differs from the technical documentation,
why the change was forced, and what it would take to go back. It is updated as phases land.

## Machine constraints discovered at kickoff

| Fact | Consequence |
| --- | --- |
| .NET SDK **10.0.402**; installed runtimes are 10.0.13 and 9.0.20 — **no .NET 8 runtime** | The solution targets `net10.0` and uses EF Core 10. |
| No outbound network: `nuget.org` and `pub.dev` fail with TLS-auth errors from a proxy | Only packages already in the local NuGet cache can be used. |
| No **Flutter SDK**, no **Git** (only the copy bundled with GitHub Desktop), no **Visual Studio** (no MSVC toolchain) | The Flutter client is written as source but cannot be built or run on this machine. |
| No SQL Server / LocalDB installed | Runtime uses the EF Core InMemory provider locally; SQL Server remains the production provider. |
| `dotnet restore` fails silently (exit 1, "Build FAILED. 0 Error(s)") for any project with 2+ direct ProjectReferences | `RestoreUseStaticGraphEvaluation=true` is set in `Directory.Build.props`; `dotnet restore ... -p:RestoreUseStaticGraphEvaluation=true` is used in scripts. |
| Parallel MSBuild builds fail silently | All builds run with `-m:1`. |
| The vstest test host aborts (`Win32Exception 5`) or hangs, even on a trivial project, confined or unconfined | Tests run through `tests/FinanceApp.TestRunner`, an in-process runner over the same xUnit attributes. |
| NuGet cache lacks SQLite providers, Moq's transitive dependency, FluentValidation, Mapster/AutoMapper, Serilog | Each has a documented substitute below. |

## Deviations

| # | Documentation says | Implemented | Why / how to revert |
| --- | --- | --- | --- |
| D1 | .NET 8, C# 12 | `net10.0`, latest C# | No .NET 8 runtime. Change `TargetFramework` in `Directory.Build.props` once .NET 8 is installed. |
| D2 | EF Core 8 | EF Core 10.0.14 | Only version in the offline cache. The code-first model, query filters and migrations are unchanged. |
| D3 | SQL Server (or SQLite) | **SQLite is now the single-PC default** (`Database:Provider = Sqlite`, one file next to the executable); SQL Server remains available for LAN mode; InMemory for tests | The owner chose a single PC. SQLite needs no server install. The EF Core SQLite packages were fetched with Node into `packages-offline` because .NET cannot reach nuget.org here. Single-PC installs create the database with `EnsureCreated` instead of the SQL Server shaped migrations (D24). |
| D4 | FluentValidation | `Guard` helpers in `FinanceApp.Application.Common` + explicit use-case checks | Package not cached. Validators can be replaced 1:1 later; error shape (field → messages) already matches. |
| D5 | Mapster or AutoMapper | Manual mapping methods in the use cases | Packages not cached; manual mapping also avoids hidden allocations. |
| D6 | Serilog file sink | `FileLoggerProvider` (daily files under `%LOCALAPPDATA%\FinancialWorkspace\logs`) | Serilog not cached. Same one-line-per-event behaviour. |
| D7 | Error messages from `.resx` | `MessageCatalog` (English/Arabic dictionary keyed by the stable codes) | `.resx` tooling absent offline. Behaviour required by Section 9.1 is preserved: stable `code` + language from `Accept-Language`. |
| D8 | Moq | Hand-written test doubles | Transitive `System.Threading.Tasks.Extensions` not cached. |
| D9 | xUnit through `dotnet test` | Same xUnit suites, executed by `FinanceApp.TestRunner` | vstest host is broken on this machine. Nothing in the test code assumes the custom runner; `dotnet test` on a normal machine runs the same suites. |
| D10 | Flutter Windows app (Section 17) | Flutter source under `client/`; windows runner not generated | No Flutter SDK/MSVC. Run `flutter create --platforms=windows .` inside `client/` once Flutter is installed, then `flutter pub get` and `flutter gen-l10n`. |
| D11 | `GetValue`-based money in Dart via `decimal` package | `Money` value type over integer minor units | Integer minor units is the alternative Section 6 explicitly allows, and it needs no package. |
| D12 | 5-file split for solution folders | Same layout; added `tests/FinanceApp.TestRunner` | Test execution workaround (D9). |
| D13 | API-30 returns `format=pdf` or `xlsx` | The API returns **CSV** (`text/csv`); PDF/XLSX are produced by the desktop client with the `pdf`/`excel` packages already declared in Section 2.2 | No server-side PDF/spreadsheet library exists in the offline package cache. CSV opens in Excel; other formats return 422 `EXPORT_FORMAT_UNSUPPORTED`. |
| D14 | Serilog / resx | see D6, D7 | — |
| D15 | `builder.Host.UseWindowsService()` (Section 17, step 3) | The desktop app starts the adjacent API executable on demand; installed logs and data stay in writable user/shared data folders | `Microsoft.Extensions.Hosting.WindowsServices` is not in the offline cache, and registering a console app with `sc create` does not make it a valid Windows service. |
| D16 | Flutter widget/golden tests (Section 11) | Not written yet | They need a Flutter toolchain to run; writing them blind would be untestable. The plan and the required cases (login, sale form, payment dialog in both locales, RTL goldens) are listed in PROGRESS.md. |
| D17 | BR-10 concurrency: `RowVersion` + HTTP 409 | `StockItem.RowVersion` is configured with `IsRowVersion()` **and** a provider-agnostic `StockItem.Version` counter is returned to clients and echoed as `expectedVersion`; a mismatch returns 409 `CONCURRENCY_CONFLICT` | The development/test provider (InMemory) has no row versions, so the row-level guard cannot be exercised here; the `Version` counter makes BR-10 testable everywhere while SQL Server keeps the `RowVersion` byte column from the document. |
| D18 | HTTPS for the local API (Section 11: "HTTPS (self-signed OK on LAN)") | The service binds **loopback HTTP on 5080** (`Urls` in `appsettings.json`); HTTPS redirection and HSTS are applied only when `Https:Redirect` is true | No certificate exists on the target machine, and `UseHttpsRedirection()` without an HTTPS endpoint would break every request the desktop client makes. Enable it once a certificate is installed. |
| D19 | Reference fonts declared in `pubspec.yaml` | The font block is **commented out** until `client/assets/fonts/*.ttf` exist; the app falls back to the system font | The Inter / IBM Plex Sans Arabic files are third-party downloads and this machine is offline; a missing asset would fail `flutter build`. Instructions are inline in `pubspec.yaml` and in PACKAGING.md. |

## Business-rule clarifications

| # | Question the document leaves open | Decision | Rationale |
| --- | --- | --- | --- |
| B1 | What happens to money already paid when a sale is voided (BR-3 / acceptance 4)? | The document total is reversed with a credit; the amount already paid stays on the account, so the balance becomes negative credit (BR-5). | Acceptance 4 only requires "a reversing credit". Keeping the payment as store credit is the bookkeeping a shop needs when the customer keeps the money on account. A refund would need a separate cash-out document, which the document does not define. |
| B2 | Installment plan when `paidNow` covers the total? | No schedule is generated (`Remaining = 0`). | FR-OUT-4 only requires a plan when `remaining > 0`. |
| B3 | Does an archived stock item appear in the sale picker? | No: stock-in and sales reject archived items. | FR-STK-6 archives instead of deleting; archived means "not in active use". |
| B4 | The ledger can hold two entries with the same timestamp (a sale writes its debit and its paid credit together) | `ClientLedgerEntry.Sequence` gives the ledger a strict order; the API orders by sequence, not by timestamp. | The running balance (`BalanceAfter`) must be reproducible; ordering by timestamp alone is not stable. |

## Flutter verification (added after the SDK was installed on this machine)

| # | Decision | Why |
| --- | --- | --- |
| D20 | Flutter **3.47.9 stable** is installed at `.flutter/flutter` (git-ignored) | Windows' Schannel stack is broken here (`SEC_E_NO_CREDENTIALS` for curl, git and .NET), but Node's OpenSSL works, so the SDK zip was downloaded with `node` and extracted with `tar`. Git comes from the GitHub Desktop bundle. |
| D21 | `intl` moved to `^0.20.3`; `pdf`, `printing` and `excel` are no longer declared | Flutter 3.47 pins `intl 0.20.x`; the export packages were unused and their transitive `objective_c` hook breaks on paths with spaces. Add them back when PDF/XLSX export is implemented (they are still listed in Section 2.2). |
| D22 | `flutter analyze` runs clean; `flutter test` cannot run in-place | The analyzer reports **No issues found** for all 43 Dart files. The test runner trips a Flutter native-asset hook that builds an unquoted command line, which fails because the workspace path contains spaces; a space-free copy still could not be used because the session cannot create the pub cache outside the workspace. Tests are committed and will run on a machine with a space-free checkout. |
| D23 | NuGet restores from nuget.org | Offline: the local user cache plus `packages-offline/` (flat `.nupkg` feed), and the global packages folder is moved to `.nuget-packages/` inside the workspace | The user profile cache is not writable in this session, and .NET's TLS cannot reach nuget.org. Packages needed by SQLite were downloaded with Node. On a networked machine, restore normally and delete the `globalPackagesFolder` override. |
| D24 | Code-first migrations apply on every provider | SQL Server runs `MigrateAsync()`; SQLite runs `EnsureCreatedAsync()` | The migrations contain SQL Server specifics (`rowversion`, `nvarchar`, `datetime2`). SQLite creates the same schema from the model, which keeps single-PC installs working without a second migration set. |

## Assumptions taken from Section 1.3

A1 stock = goods inventory; A2 one workspace per install with exactly one Host; A3 access requests are
approved by an Admin/Host; A4 sales may be paid fully, partially or by instalments; A5 one currency per
workspace; A6 database chosen by configuration; A7 purchase and sale prices per item with per-movement
price snapshots. Item master data keeps `NameEn`/`NameAr` as in Section 7.

## Version 1.1 (2026-11-27): cashier, barcodes, printing

| # | Decision | Why |
| --- | --- | --- |
| D25 | Printing uses the Windows spooler through `package:win32` (GDI bitmaps + raw ESC/POS), not `pdf`/`printing` | Labels and receipts are drawn by Flutter, so Arabic shaping and RTL are exact on any printer, including thermal printers without Arabic fonts. No native build step and no runtime download (the `printing` plugin fetches PDFium at build time); fully offline. |
| D26 | SQLite schema changes are applied by `SqliteSchemaUpgrader` (idempotent column/index checks) after `EnsureCreated` | Replaces the missing upgrade path of D24 without a second migration set. Every new column needs a step there and a normal EF migration for SQL Server. |
| D27 | Cashier sales without a client use one hidden "cash customer" per workspace and must be paid in full | Keeps `SaleDocument.ClientId` and the ledger model unchanged; nobody can owe money as an anonymous customer. |
| D28 | The desktop client starts the API on a free loopback port with `--parent-pid` | Avoids port 5080 conflicts and orphaned API processes. The API stops itself when the client exits. |
| D29 | A per-install random JWT key replaces the placeholder in `appsettings.json` (`jwt-signing.key` beside the database) | The shipped placeholder was identical on every install. An explicit key in configuration still wins (LAN mode, tests). |
| D30 | `scripts/flutter-offline.ps1` runs any Flutter command on a temporary drive letter with workspace-local caches | Resolves D22: `flutter test` and `flutter analyze` now run on this machine (18 tests pass). |
| D31 | Monthly instalment dates are counted from the first due date on server and client | The chained calculation drifted (Jan 31 → Feb 28 → Mar 28). Found when the client tests ran for the first time. |
| D32 | Role `Cashier` (sell only). Back-office endpoints carry `[Authorize(Roles = RoleGroups.BackOffice)]`; purchase prices are omitted from stock DTOs for cashiers | Cost prices must never reach a cashier, so the API enforces it, not only the UI. |
| D33 | Customer numbers must be Egyptian mobiles (11 digits, `01…`), normalized from `+20`/`0020`; the till requires a customer before paying | Shop rule from the owner (2026-11-27). Existing clients with other numbers keep them until their phone is edited. |
| D34 | Only Host/Admin ("manager") create, edit or archive items, receive stock and generate barcodes (`RoleGroups.Management`) | Owner's rule (2026-11-27). Staff keeps selling and viewing stock. |
| D35 | Items sold by length use unit `m`; the sale price is the price per meter and quantities keep 3 decimals | Reuses the decimal quantity model; the till asks for the length of measured items (m, kg). |
| D36 | Manual barcodes are limited to printable ASCII | Code 128 cannot encode Arabic text; refusing it at entry avoids labels that cannot print or scan. |
| D37 | Invoices and payment receipts are archived client-side as single-image PDFs written by `core/pdf/image_pdf.dart` | Same Flutter rendering as the printed receipt (exact Arabic), no PDF package, no font files, fully offline. Payments got serial numbers (`PY-000001`) for the file name. |
