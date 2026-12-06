# Codebase analysis and refactor plan

Date: 2026-11-27. Status: **proposal, waiting for approval**. Nothing in the code has been changed yet.

## 1. What the project is today

A Windows desktop app for a stock/inventory shop with client accounts (instalments, ledger, payments),
in English and Arabic (RTL). It is already split into a desktop client and a local service:

| Part | Tech | Size | State |
| --- | --- | --- | --- |
| `client/` | Flutter 3.47 (Riverpod, go_router, dio, window_manager) | 43 Dart files, 15 screens | Builds; `flutter analyze` clean; widget tests never ran |
| `src/` | ASP.NET Core on .NET 10, Clean Architecture (Domain / Application / Infrastructure / Api), EF Core | ~33 endpoints | Solid; 87 automated tests pass |
| Database | SQLite file (single PC), SQL Server optional | 14 tables | Created with `EnsureCreated` |
| `installer/` | Inno Setup | — | A setup exe was built on 21 Nov (`publish/local/FinancialWorkspace-1.0.0-setup.exe`) |

How it runs: `finance_workspace.exe` starts, checks `http://127.0.0.1:5080/health`, and if the API is not
up it launches `api\FinanceApp.Api.exe` as a detached process, then talks to it over HTTP with JWT auth.

**Overall verdict:** the business core (domain rules, ledger, instalments, tests) is good and worth
keeping. The weak spots are the desktop "plumbing" (how the two processes live together, upgrades,
security of the local service) and the repository hygiene, plus a few unfinished features.

## 2. Issues found

### High priority

1. **Shared, hard-coded JWT signing key.** `appsettings.json` ships
   `"SigningKey": "CHANGE-THIS-BEFORE-DEPLOYMENT-..."` and the installer copies it unchanged. Every
   install signs tokens with the same public key, so anyone who can reach the port can forge an Admin
   token. Fix: generate a random key per install (first run) and store it in `%ProgramData%` with ACLs.
2. **No database upgrade path.** SQLite databases are created with `EnsureCreated()`, which never alters
   an existing schema. The moment we add a column (for example `Barcode`), existing customer databases
   break. Fix: a SQLite migration set (or provider-specific migrations) and `Migrate()` on every provider.
3. **API process lifecycle.** The API is started detached and never stopped; it keeps running after the
   app closes, on a fixed port 5080. If 5080 is taken, the app silently fails (it only `debugPrint`s).
   Two Windows users on one PC would share one API. Fix: the client owns the API process (start, health
   wait, shutdown on exit, crash restart), uses a free port passed on the command line, and shows a real
   error screen when the service cannot start.
4. **Installer leftovers.** The `.iss` still stops/deletes a Windows service and a `FinancialWorkspaceApi`
   scheduled task that the current design no longer creates (D15), and the backup task runs with
   `/RL HIGHEST`. Clean these up.

### Medium priority

5. **Repository hygiene.** The project folder holds the Flutter SDK (`.flutter`), pub cache, NuGet
   packages, `.tools`, three `.build-temp*` folders, `bin/obj`, `client/build`, `publish/` (300 MB) and
   build logs. There is **no git history**. Fix: `git init`, a proper `.gitignore`, move SDKs/caches out.
6. **The folder path contains spaces** (`desktop financial app`). This is the documented reason the
   `pdf`/`printing` packages were removed (D21) and why `flutter test` cannot run (D22). Barcode printing
   needs those packages, so this becomes a blocker. Fix: move to a space-free path, for example
   `E:\systems\financial-app` (needs your OK, see section 5).
7. **Flutter tests never executed** (D16/D22). There are 4 test files and no golden/RTL tests.
8. **Unfinished features from the spec:** invoice print/PDF (FR-OUT-7), client statement PDF/XLSX
   (D13), barcode-style item entry (FR-IN-3), and the reference fonts are not bundled (D19), so Arabic
   renders in the system font.
9. **Dead weight in the API bundle:** SQL Server + Azure Identity + MSAL DLLs ship in every single-PC
   install (~half of the publish folder) although the default is SQLite.
10. **Logs** of the API go to `%LOCALAPPDATA%` of whoever started it, while data lives in `%ProgramData%`;
    support will look in two places.

### Low priority / enhancement ideas

- Swagger is exposed whenever the environment is Development; make sure installs never run as Development.
- Settings such as the API URL are compile-time (`String.fromEnvironment`); a small config file would help.
- No auto-update; no in-app backup/restore screen (backup is a scheduled PowerShell script).
- No crash reporting / log viewer inside the app.

## 3. Stack decision: keep Flutter + .NET

I recommend **keeping the current stack** and refactoring it, not rewriting:

- It is already a native Windows desktop app; Flutter renders Arabic/RTL well and the 15 screens exist.
- The .NET domain/ledger code is the valuable part and has 87 passing tests. A rewrite (WPF, WinUI,
  Electron, Tauri) would throw that away and re-introduce bugs in money logic.
- Everything needed for barcodes and printing exists in this stack:
  - Generation: the pure-Dart `barcode` package (EAN-13, EAN-8, UPC-A, Code 128, Code 39, QR, DataMatrix)
    rendered to SVG/PDF.
  - Printing: the `pdf` + `printing` packages (Windows print dialog, any installed printer, including
    label printers through their Windows driver). Optional raw ZPL for Zebra printers later.
  - USB scanners: they act as keyboards ("keyboard wedge"), so no driver work is needed, just input
    handling in Flutter.
  - Camera scanning: ZXing.Net on the .NET side (or the `zxing2` Dart port) decoding frames from the
    webcam. This is the least mature piece on Windows, so it is planned as an optional phase.

The alternative I considered was a single-process app (embedding the domain logic directly in Flutter or
moving to WPF). It removes the local HTTP service, but costs a full rewrite. The service model also keeps
the door open for the LAN/office mode the spec already supports, so I would keep it and fix its lifecycle.

## 4. Proposed plan

Each phase ends with a build that runs and the existing tests green.

### Phase A — Foundation (no visible feature change)
1. Move the project to a space-free path, `git init`, write `.gitignore`, first commit of the source only.
2. Move SDKs and caches out of the repo; drop stale `.build-temp*`, logs and `publish/` from source control.
3. Remove SQL Server/Azure packages from the default build (keep them behind a build flag for LAN mode).
4. Add a SQLite migration set and switch every provider to `Migrate()`; add a test that upgrades an old
   database file created with `EnsureCreated`.

### Phase B — Proper desktop runtime
1. Client-owned API process: free port, start on launch, health wait with a splash screen, clean shutdown
   on exit, restart on crash, readable error screen.
2. Per-install random JWT key and a per-launch shared secret header so only the desktop client can call
   the local API.
3. One data folder (`%ProgramData%\FinancialWorkspace`) for DB, logs, backups and config.
4. Fix the installer (remove service/task leftovers, bundle fonts, single setup exe).
5. Get `flutter test` running and add the planned widget + RTL golden tests.

### Phase C — Barcodes
1. Data: `Barcode` (string, optional, unique per workspace) and `BarcodeType` on `StockItem`; migration;
   API `GET /stock-items/by-barcode/{code}`; search also matches barcodes.
2. Generation: "Generate barcode" on the item form. Internal codes use EAN-13 with a reserved in-store
   prefix (`20`–`29`) and a correct check digit, or Code 128 for free-text codes. Existing manufacturer
   barcodes can be typed or scanned in.
3. USB scanner input: a global listener that recognises scanner bursts (fast keystrokes ending in Enter),
   so scanning works on Sell and Stock-In screens without clicking a field: scan adds the item or bumps its
   quantity; unknown codes offer "create item with this barcode". Also usable in the stock list search.
4. Camera scanning (optional): a scan dialog that opens the webcam and decodes with ZXing; works for
   EAN/UPC/Code 128/QR.

### Phase D — Printing
1. Re-add `pdf` + `printing` (possible once the path has no spaces).
2. Label designer presets: A4 sheets (e.g. 3×8, 4×10 labels) and single-label roll printers
   (e.g. 50×25 mm, 40×30 mm). Each label: name (EN or AR), barcode, code, price.
3. Print labels from the item detail page (choose quantity), from the stock list (multi-select), and
   right after a Stock-In (one label per received unit).
4. Print preview, printer choice, remembered default label printer and template in settings.
5. Same infrastructure gives invoice printing (A4 and 80 mm receipt) and client statement PDF.

### Phase E — Cashier (POS) mode, added 2026-11-27 at your request
Today every sale needs a registered client and goes through a long form (`new_sale_page.dart`, ~700
lines), which is slow at a counter. The cashier mode adds a second, fast way to sell; the existing
"credit sale with instalments" flow stays for account customers.

1. **Walk-in customer:** sales no longer require a client. A built-in "Cash customer" is used by
   default; picking a real client is optional (needed only for credit/instalments).
2. **One full-screen cashier screen**, scan-first: the cursor is always ready for the scanner, every scan
   adds the item or increases its quantity, large cart lines, big total, big buttons usable by touch.
3. **Keyboard shortcuts** for the counter: F2 search item, F4 change quantity, Del remove line,
   F8 discount, F12 / Enter pay, Esc cancel, plus quick buttons for favourite items without barcodes.
4. **Fast payment:** cash with "amount given → change due", card/transfer, split payment; one keypress
   completes the sale, prints the receipt and clears the screen for the next customer.
5. **Hold / resume** a sale (customer forgot something) and **returns/refunds** by scanning the receipt.
6. **Receipts:** 80 mm (and 58 mm) thermal receipt with shop name/logo, EN or AR, optional QR; optional
   cash-drawer opening through the receipt printer.
7. **Shifts:** open shift with starting cash, close shift with counted cash, end-of-day (Z) report per
   cashier; a simple "Cashier" role that can only sell.
8. **Simpler navigation:** cashiers land directly on the cashier screen; admin screens stay in the menu.

Phase E builds on C (scanning) and D (printing), so the order becomes A → B → C → D → E, with the
walk-in customer change able to start early.

Rough effort: A ≈ 1 session, B ≈ 1–2, C ≈ 1–2 (camera +1), D ≈ 1–2, E ≈ 2–3.

## 5. Decisions needed from you

1. **Stack:** keep Flutter + .NET and refactor (recommended), or rewrite in another stack?
2. **Folder move:** may I move the project to `E:\systems\financial-app` (no spaces)? Recommended; the
   printing packages need it.
3. **Hardware:** which barcode scanner (USB/keyboard, Bluetooth, webcam only) and which label printer
   (normal A4 printer with label sheets, or a thermal label printer such as Zebra/Xprinter, and its label
   size)?
4. **Barcode format:** do your products already carry manufacturer barcodes (EAN/UPC), or should the app
   generate all codes?
5. **Cashier:** receipt printer width (80 mm or 58 mm)? Is there a cash drawer? Touch screen or keyboard?
   *Answered so far:* keyboard till (so the design is keyboard-first). Printer photo shows an
   **Xprinter XP-233B** thermal barcode/label printer: paper 20–60 mm, 127 mm/s, USB, ESC/POS, 12 V
   cash-drawer port. It cannot take 80 mm paper, so either there is a separate 80 mm receipt printer or
   receipts print at 58 mm on this unit. Plan impact: labels print through the Windows driver as a PDF
   page sized to the label (works with any driver), with raw ESC/POS as a fallback; the cash drawer can
   be opened through this printer's port. Working assumption (your "ok"): this one printer handles both 58 mm receipts
   and labels. Still to confirm: label size.
