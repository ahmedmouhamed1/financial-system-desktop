# Financial Workspace App: Full Technical Documentation

**Platform:** Windows desktop (Flutter UI) + ASP.NET Core Web API (C#) **Languages:** English (LTR) and Arabic (RTL) **Audience:** AI coding agent and developers. Every section is written as an explicit instruction. Follow IDs (FR-x, BR-x, API-x) when implementing and when reporting progress.

---

## 0. How the AI Agent Must Use This Document

1. Implement in the order of **Section 12 (Implementation Plan)**. Do not skip phases.
2. Every feature has an ID. After finishing a feature, report the ID and its acceptance criteria result.
3. Never hard-code user-visible text. All strings go through localization (Section 9).
4. Never use `double` for money. Use `decimal` (C#) and a decimal type or integer minor units in Dart (Section 6).
5. If something is ambiguous, use the **Assumptions** in Section 1.3 and list what you assumed in your report.

---

## 1. Project Overview

### 1.1 Purpose

A desktop application for managing a stock/inventory business with client accounts. The workspace owner (Host/Admin) controls who can log in. Staff record stock purchases (stock in) and sales (stock out). Each client has a profile that logs every transaction, the total cost, the amount paid, the remaining balance, and a payment schedule (what the client must pay and when).

### 1.2 Core Features (from the requirements)

| # | Feature |
| --- | --- |
| 1 | Login to a workspace, with access approved by the workspace Host/Admin |
| 2 | Stock catalog: each stock item has a **name**, a **code**, a **quantity (stock number)** and **prices** |
| 3 | **Enter stock** (stock in) and **sell stock** (stock out); every movement records the item name and code |
| 4 | Clients: each has a **name** and a **phone number** (required) |
| 5 | Client profile: transaction **logs**, **cost**, **remaining money**, and **payment schedule** (amount due and due date) |
| 6 | Full **English and Arabic** support, including right-to-left layout |

### 1.3 Assumptions (change only if the owner says so)

- **A1.** "Stock" means inventory items (goods). If it means securities/shares, keep the same model: item = instrument, code = ticker.
- **A2.** One installation serves one or more workspaces. Each workspace has exactly one Host (the creator) who is also an Admin.
- **A3.** New users **request access**; the Host/Admin **approves or rejects**. The Admin can also create users directly.
- **A4.** A sale to a client can be fully paid, partially paid, or on credit with installments.
- **A5.** One currency per workspace (configurable, default `EGP`). No multi-currency conversion.
- **A6.** The backend runs on the same machine or a LAN server. Database: SQL Server (default) or SQLite for single-PC mode.
- **A7.** Prices: each item has a **purchase price** (cost) and a **sale price**. Each movement stores the actual unit price used (snapshot).

---

## 2. Technology Stack

### 2.1 Backend (C# / .NET)

- .NET 8, ASP.NET Core Web API (controllers), C# 12
- Entity Framework Core 8 (code-first migrations)
- SQL Server (or SQLite via a configuration switch)
- Authentication: JWT access token (15 min) + refresh token (7 days, stored hashed)
- Password hashing: `PasswordHasher<T>` (PBKDF2) or Argon2
- Validation: FluentValidation
- Mapping: Mapster or AutoMapper
- Logging: Serilog (file sink)
- API docs: Swagger/OpenAPI
- Tests: xUnit, FluentAssertions, Moq, `WebApplicationFactory`

### 2.2 Frontend (Flutter, Windows desktop)

- Flutter stable, Dart 3, target `windows`
- State management: `flutter_riverpod`
- Routing: `go_router`
- HTTP: `dio` with interceptors (auth header, refresh on 401, language header)
- Secure storage: `flutter_secure_storage`
- Localization: `flutter_localizations`, `intl`, ARB files
- Models: `freezed` + `json_serializable`
- Desktop: `window_manager` (min window size 1100x700)
- Tables: `data_table_2`
- Charts (dashboard): `fl_chart`
- Printing/export (phase 6): `pdf`, `printing`, `excel`

### 2.3 Architecture

**Backend: Clean Architecture** (dependencies point inward)

```
src/
  FinanceApp.Domain/          Entities, enums, domain rules (no dependencies)
  FinanceApp.Application/     Use cases (commands/queries), DTOs, interfaces, validators
  FinanceApp.Infrastructure/  EF Core DbContext, repositories, JWT, hashing
  FinanceApp.Api/             Controllers, middleware, DI setup, Swagger
tests/
  FinanceApp.UnitTests/
  FinanceApp.IntegrationTests/
```

**Frontend: feature-first folders**

```
lib/
  main.dart
  app/            app.dart, router.dart, theme/ (tokens, light, dark)
  core/           api_client.dart, errors, formatters, widgets/ (shared)
  l10n/           app_en.arb, app_ar.arb
  features/
    auth/         data/ domain/ presentation/
    workspace/    (members, approvals)
    stock/        (items, movements)
    clients/      (list, profile, ledger, schedule)
    dashboard/
    settings/
```

Each feature has `data/` (API + DTOs), `domain/` (models), `presentation/` (screens, widgets, providers).

---

## 3. Roles and Permissions

| Role | Description |
| --- | --- |
| **Host** | Creator of the workspace. All Admin rights plus transfer or delete the workspace. Exactly one per workspace. |
| **Admin** | Approves/rejects users, manages members, edits prices, voids transactions, sees all reports. |
| **Staff** | Enters stock, sells stock, manages clients, records payments. Cannot manage users or void transactions. |

**Permission matrix**

| Action | Host | Admin | Staff |
| --- | :-: | :-: | :-: |
| Approve/reject/disable users | Yes | Yes | No |
| Create/edit stock items | Yes | Yes | Yes (no price edit) |
| Edit item prices | Yes | Yes | No |
| Stock in / Sale | Yes | Yes | Yes |
| Void a transaction | Yes | Yes | No |
| Create/edit clients | Yes | Yes | Yes |
| Record client payment | Yes | Yes | Yes |
| View reports and audit log | Yes | Yes | No |
| Workspace settings | Yes | Yes | No |

---

## 4. Functional Requirements

### 4.1 Authentication and Workspace (FR-AUTH)

- **FR-AUTH-1 Create workspace:** First run shows "Create workspace" (workspace name, host full name, email, password). Creates the Host user with status `Active`.
- **FR-AUTH-2 Login:** Fields: workspace code, email, password. Success returns tokens. Show localized errors for wrong credentials, `Pending`, `Rejected`, `Disabled`.
- **FR-AUTH-3 Request access:** A person enters workspace code, full name, email, password. Account is created with status `Pending` and cannot log in.
- **FR-AUTH-4 Approval:** Admin/Host sees a "Pending requests" list, can **Approve** (choose role Admin or Staff) or **Reject** (optional reason). Approved users become `Active`.
- **FR-AUTH-5 Member management:** Admin can create a user directly, change role, disable/enable, reset password. Host cannot be disabled.
- **FR-AUTH-6 Session:** Auto-refresh token. Logout clears secure storage. Lock after 5 failed attempts for 10 minutes.
- **FR-AUTH-7 Remember workspace code** on the login screen (not the password).

### 4.2 Stock Catalog (FR-STK)

- **FR-STK-1** Create/edit/archive a stock item with: **code** (unique per workspace, required), **name** (required), optional name in Arabic, unit (piece, kg, box, custom), **purchase price**, **sale price**, **low-stock threshold**, category (optional), notes.
- **FR-STK-2** Show **current quantity** (computed from movements, cached on the item).
- **FR-STK-3** List with search (by name or code), filter (category, low stock, archived), sort, pagination (25/50/100).
- **FR-STK-4** Item detail page shows price history and movement history.
- **FR-STK-5** Price changes are stored in `StockPriceHistory` (who, when, old/new).
- **FR-STK-6** Archive instead of delete when the item has movements.

### 4.3 Stock In (FR-IN)

- **FR-IN-1** Create a **Stock In** document with: date/time (default now), supplier name (optional text), notes, and one or more lines.
- **FR-IN-2** Each line: **item (shows name and code)**, quantity (> 0), unit cost (default = item purchase price, editable).
- **FR-IN-3** Item picker supports search by name or code and barcode-style code entry (type code and press Enter).
- **FR-IN-4** On save: quantities increase, a movement of type `In` is logged per line with item name and code snapshot.
- **FR-IN-5** Optionally update the item purchase price to the new unit cost (checkbox).

### 4.4 Sell Stock (FR-OUT)

- **FR-OUT-1** Create a **Sale** document with: date/time, **client (required: name and number)**, lines, discount (amount), amount paid now, payment method (cash, transfer, other), notes.
- **FR-OUT-2** Each line: item (name and code), quantity (> 0, cannot exceed available), unit price (default = sale price; editable by staff only if setting `AllowStaffPriceOverride` is true).
- **FR-OUT-3** Totals: subtotal, discount, **total**, **paid now**, **remaining** (= total - paid now).
- **FR-OUT-4** If remaining > 0, user must choose: **single due date** or **installment plan** (number of installments, first due date, interval: weekly/monthly or custom). The system generates the schedule (see BR-6).
- **FR-OUT-5** On save: quantities decrease, `Out` movements are logged with name/code snapshot, a ledger entry (debit) is added to the client, and any paid amount is a ledger entry (credit).
- **FR-OUT-6** Block the sale and show a localized message if any line exceeds available stock.
- **FR-OUT-7** Print/export the invoice as PDF (phase 6).

### 4.5 Clients (FR-CLI)

- **FR-CLI-1** Create/edit client: **name** (required), **phone number** (required, unique per workspace), optional second phone, address, notes.
- **FR-CLI-2** List with search by name or phone, filter (has balance due, overdue), sort by balance.
- **FR-CLI-3** **Client profile page** (tabs):
  1. **Summary:** total purchases (cost), total paid, **remaining balance**, next due payment (amount and date), overdue amount.
  2. **Logs / Ledger:** chronological list of every event: sale, payment, adjustment, void. Columns: date, type, reference no., items (name and code), debit, credit, running balance, user.
  3. **Payment schedule:** list of due items: due date, amount, paid amount, status (`Upcoming`, `DueToday`, `Overdue`, `Paid`, `Partial`).
  4. **Purchases:** list of sales documents with details.
- **FR-CLI-4** **Record payment** from the profile: amount, date, method, note. The payment is **allocated to the oldest unpaid installment first** (BR-7) and creates a credit ledger entry.
- **FR-CLI-5** **Adjustment** (Admin only): manual debit/credit with a required reason.
- **FR-CLI-6** Export the client statement to PDF/Excel (phase 6).

### 4.6 Dashboard (FR-DASH)

- Cards: total stock value (at cost), items below threshold, today's sales, total receivables, overdue receivables.
- List: payments due in the next 7 days. Chart: sales last 30 days.

### 4.7 Settings (FR-SET)

- Language (English / Arabic, switch instantly), theme (light/dark), currency code and symbol, date format, low-stock default, `AllowStaffPriceOverride`, number format (Western digits or Arabic-Indic digits).

### 4.8 Audit Log (FR-AUD)

Record: login, user approval, price change, stock in, sale, payment, void, adjustment, settings change. Admin can view and filter by date, user, type.

---

## 5. Business Rules

- **BR-1 Stock quantity** = sum(In) - sum(Out) +/- adjustments. Never negative. Enforce in a database transaction.
- **BR-2 Snapshots:** Movement lines store `ItemCode`, `ItemName`, and unit price at the time of the transaction so history never changes when the item is edited.
- **BR-3 Immutability:** Posted documents are never edited or deleted. Corrections use **Void** (Admin), which creates reversing movements and ledger entries and marks the document `Voided`.
- **BR-4 Sale total:** `total = sum(qty * unitPrice) - discount`; discount cannot exceed subtotal.
- **BR-5 Client balance** = sum(debits) - sum(credits) from the ledger. Positive = the client owes money. Overpayment is stored as a negative balance (credit) and shown as "Credit".
- **BR-6 Schedule generation:** For remaining `R` and `n` installments: each = `round(R / n, 2)`; the **last installment absorbs the rounding difference** so the sum equals `R` exactly. Dates: first due date, then add the interval.
- **BR-7 Payment allocation:** Apply the payment to unpaid installments ordered by due date ascending. A partially covered installment becomes `Partial`. Any amount beyond all installments becomes client credit.
- **BR-8 Status calculation:** `Overdue` if due date < today and not fully paid; `DueToday` if due date = today; `Upcoming` otherwise; computed on read, not stored.
- **BR-9 Phone uniqueness** per workspace; normalize (strip spaces and dashes).
- **BR-10 Concurrency:** Use a `RowVersion` on stock items; on conflict return HTTP 409 and ask the user to retry.
- **BR-11 Time:** Store UTC, display local time.

---

## 6. Money Handling

- C#: `decimal(18,2)` for amounts, `decimal(18,3)` for quantities.
- JSON: send money as **strings** (`"1250.50"`) to avoid float errors.
- Dart: parse with the `decimal` package (or integer minor units). Never `double`.
- Format money with `intl` `NumberFormat.currency` using the active locale.

---

## 7. Data Model (EF Core, code-first)

All tables include `Id (Guid)`, `WorkspaceId (Guid)`, `CreatedAtUtc`, `CreatedBy` unless noted. Add a global query filter on `WorkspaceId`.

**Workspace**: Id, Name, Code (unique, short), CurrencyCode, CurrencySymbol, HostUserId, Settings (JSON).

**User**: Id, WorkspaceId, FullName, Email (unique per workspace), PasswordHash, Role (Host/Admin/Staff), Status (Pending/Active/Rejected/Disabled), RejectionReason, FailedLoginCount, LockoutEndUtc, PreferredLanguage (`en`/`ar`), ApprovedBy, ApprovedAtUtc.

**RefreshToken**: Id, UserId, TokenHash, ExpiresAtUtc, RevokedAtUtc.

**StockItem**: Id, WorkspaceId, Code (unique per workspace), NameEn, NameAr (nullable), Unit, PurchasePrice, SalePrice, QuantityOnHand, LowStockThreshold, Category, Notes, IsArchived, RowVersion.

**StockPriceHistory**: Id, StockItemId, OldPurchasePrice, NewPurchasePrice, OldSalePrice, NewSalePrice, ChangedBy, ChangedAtUtc.

**StockInDocument**: Id, Number (sequential per workspace, e.g. `IN-000123`), DateUtc, SupplierName, Notes, TotalCost, Status (Posted/Voided).

**SaleDocument**: Id, Number (`SL-000123`), DateUtc, ClientId, Subtotal, Discount, Total, PaidNow, Remaining, PaymentMethod, Notes, Status (Posted/Voided).

**StockMovement**: Id, DocumentType (StockIn/Sale/Void/Adjustment), DocumentId, StockItemId, **ItemCode**, **ItemName** (snapshots), Direction (In/Out), Quantity, UnitPrice, LineTotal, DateUtc.

**Client**: Id, Name, Phone (normalized, unique per workspace), Phone2, Address, Notes, IsArchived.

**ClientLedgerEntry**: Id, ClientId, DateUtc, Type (Sale/Payment/Adjustment/Void), ReferenceType, ReferenceId, ReferenceNumber, Description, Debit, Credit, BalanceAfter, CreatedBy.

**PaymentScheduleItem**: Id, ClientId, SaleDocumentId, InstallmentNo, DueDate (date), Amount, PaidAmount.

**Payment**: Id, ClientId, DateUtc, Amount, Method, Note, Status (Posted/Voided).

**PaymentAllocation**: Id, PaymentId, ScheduleItemId, Amount.

**AuditLog**: Id, UserId, Action, EntityType, EntityId, DetailsJson, CreatedAtUtc.

**Indexes:** StockItem(WorkspaceId, Code) unique; Client(WorkspaceId, Phone) unique; ClientLedgerEntry(ClientId, DateUtc); PaymentScheduleItem(ClientId, DueDate).

---

## 8. REST API Specification

Base path: `/api/v1`. JSON. Header `Authorization: Bearer <jwt>` except where noted. Header `Accept-Language: en|ar` controls error message language.

**Error format (all errors):**

```json
{ "code": "STOCK_INSUFFICIENT", "message": "Localized text", "details": { "itemCode": "A100", "available": "3" } }
```

Status codes: 400 validation, 401 unauthenticated, 403 forbidden, 404 not found, 409 conflict, 422 business rule.

### 8.1 Auth

| ID | Method and Path | Body / Notes |
| --- | --- | --- |
| API-1 | `POST /auth/workspaces` | `{workspaceName, fullName, email, password}` creates workspace and Host (anonymous) |
| API-2 | `POST /auth/login` | `{workspaceCode, email, password}` returns `{accessToken, refreshToken, user}` (anonymous) |
| API-3 | `POST /auth/request-access` | `{workspaceCode, fullName, email, password}` creates Pending user (anonymous) |
| API-4 | `POST /auth/refresh` | `{refreshToken}` |
| API-5 | `POST /auth/logout` | revokes the refresh token |

### 8.2 Users (Admin/Host)

| ID | Method and Path | Notes |
| --- | --- | --- |
| API-6 | `GET /users?status=` | list members |
| API-7 | `POST /users/{id}/approve` | `{role}` |
| API-8 | `POST /users/{id}/reject` | `{reason}` |
| API-9 | `POST /users` | create active user |
| API-10 | `PATCH /users/{id}` | role, enable/disable |
| API-11 | `POST /users/{id}/reset-password` | `{newPassword}` |

### 8.3 Stock

| ID | Method and Path | Notes |
| --- | --- | --- |
| API-12 | `GET /stock-items?search=&lowStock=&archived=&page=&pageSize=` | paged |
| API-13 | `POST /stock-items` | create |
| API-14 | `PUT /stock-items/{id}` | update (prices need Admin) |
| API-15 | `POST /stock-items/{id}/archive` |  |
| API-16 | `GET /stock-items/{id}/movements` | history |
| API-17 | `POST /stock-in` | `{date, supplierName, notes, lines:[{stockItemId, quantity, unitCost}], updatePurchasePrice}` |
| API-18 | `GET /stock-in` and `GET /stock-in/{id}` |  |
| API-19 | `POST /stock-in/{id}/void` | Admin |

### 8.4 Sales

| ID | Method and Path | Notes |
| --- | --- | --- |
| API-20 | `POST /sales` | `{clientId, date, lines:[{stockItemId, quantity, unitPrice}], discount, paidNow, paymentMethod, notes, plan:{type:"single" or "installments", firstDueDate, count, interval}}` |
| API-21 | `GET /sales` and `GET /sales/{id}` |  |
| API-22 | `POST /sales/{id}/void` | Admin |

### 8.5 Clients

| ID | Method and Path | Notes |
| --- | --- | --- |
| API-23 | `GET /clients?search=&hasBalance=&overdue=&page=` | list with balance |
| API-24 | `POST /clients` and `PUT /clients/{id}` |  |
| API-25 | `GET /clients/{id}` | summary (total, paid, remaining, next due, overdue) |
| API-26 | `GET /clients/{id}/ledger?from=&to=&page=` | logs |
| API-27 | `GET /clients/{id}/schedule` | due items with computed status |
| API-28 | `POST /clients/{id}/payments` | `{amount, date, method, note}` |
| API-29 | `POST /clients/{id}/adjustments` | Admin, `{type, amount, reason}` |
| API-30 | `GET /clients/{id}/statement?format=pdf` or `xlsx` | phase 6 |

### 8.6 Other

| ID | Method and Path | Notes |
| --- | --- | --- |
| API-31 | `GET /dashboard` | cards and lists |
| API-32 | `GET /settings` and `PUT /settings` |  |
| API-33 | `GET /audit-logs?from=&to=&userId=&type=` | Admin |

**Transactions:** API-17, API-20, API-22, API-28 must run inside one database transaction (stock + ledger + schedule + audit together, or nothing).

---

## 9. Localization (English and Arabic)

### 9.1 Rules

- Two ARB files: `lib/l10n/app_en.arb` (template) and `lib/l10n/app_ar.arb`. Generate with `flutter gen-l10n`.
- `MaterialApp` uses `localizationsDelegates`, `supportedLocales: [Locale('en'), Locale('ar')]`, and a Riverpod `localeProvider` so switching is instant and saved in settings.
- **RTL:** Flutter flips layout automatically for `ar`. Use `EdgeInsetsDirectional`, `AlignmentDirectional`, `start/end` instead of `left/right`. Mirror directional icons (back arrows, chevrons). Do **not** mirror numbers, logos, or a chart's time axis.
- **Fonts:** English `Inter`; Arabic `IBM Plex Sans Arabic` or `Cairo`. Select by locale in the theme.
- **Numbers and dates:** use `intl` with the active locale. Setting: Western digits (0-9) or Arabic-Indic digits.
- **Data language:** item names have `NameEn` and `NameAr`; display the one matching the locale, fall back to the other if empty. **Code is never translated.**
- **Backend:** error messages from `.resx` resource files (`Messages.resx`, `Messages.ar.resx`) selected by `Accept-Language`. Return stable error `code` values so the UI can also map them.
- **Never concatenate** translated strings; use ICU placeholders: `"remainingAmount": "Remaining: {amount}"`.

### 9.2 Seed Translation Keys

| Key | English | Arabic |
| --- | --- | --- |
| appTitle | Financial Workspace | مساحة العمل المالية |
| login | Log in | تسجيل الدخول |
| workspaceCode | Workspace code | رمز مساحة العمل |
| email | Email | البريد الإلكتروني |
| password | Password | كلمة المرور |
| requestAccess | Request access | طلب الانضمام |
| pendingApproval | Waiting for admin approval | في انتظار موافقة المدير |
| approve | Approve | موافقة |
| reject | Reject | رفض |
| dashboard | Dashboard | لوحة التحكم |
| stock | Stock | المخزون |
| itemName | Item name | اسم الصنف |
| itemCode | Item code | كود الصنف |
| quantity | Quantity | الكمية |
| purchasePrice | Purchase price | سعر الشراء |
| salePrice | Sale price | سعر البيع |
| stockIn | Stock in | إدخال مخزون |
| sellStock | Sell stock | بيع مخزون |
| clients | Clients | العملاء |
| clientName | Client name | اسم العميل |
| clientPhone | Phone number | رقم الهاتف |
| clientProfile | Client profile | ملف العميل |
| ledger | Account log | سجل الحساب |
| totalCost | Total cost | إجمالي التكلفة |
| paid | Paid | المدفوع |
| remaining | Remaining | المتبقي |
| dueDate | Due date | تاريخ الاستحقاق |
| installment | Installment | قسط |
| recordPayment | Record payment | تسجيل دفعة |
| overdue | Overdue | متأخر |
| upcoming | Upcoming | قادم |
| partial | Partially paid | مدفوع جزئيا |
| lowStock | Low stock | مخزون منخفض |
| insufficientStock | Not enough stock for {item} ({code}). Available: {available} | لا يوجد مخزون كاف للصنف {item} ({code}). المتاح: {available} |
| settings | Settings | الإعدادات |
| language | Language | اللغة |
| save | Save | حفظ |
| cancel | Cancel | إلغاء |
| search | Search | بحث |
| void | Void | إلغاء المستند |
| logout | Log out | تسجيل الخروج |

---

## 10. Screens (Flutter, Windows)

Min window 1100x700. Layout: **left sidebar** (right side in Arabic, automatic) + top bar + content area.

| # | Screen | Key elements |
| --- | --- | --- |
| S1 | Create Workspace | form, language toggle |
| S2 | Login | workspace code, email, password, "Request access" link, language toggle |
| S3 | Request Access / Pending | form, then a status message |
| S4 | Dashboard | 5 KPI cards, due-soon list, sales chart |
| S5 | Stock List | search, filters, table (code, name, qty, buy, sell, status), "Add item" |
| S6 | Stock Item Form (dialog) | all item fields |
| S7 | Stock Item Detail | price history, movements table |
| S8 | Stock In | header fields + editable lines grid + totals |
| S9 | New Sale | client picker (name and phone), lines grid, discount, paid now, payment plan panel, totals |
| S10 | Clients List | search, balance and overdue chips |
| S11 | Client Profile | header (name, phone, balance), 4 tabs (Summary, Ledger, Schedule, Purchases), "Record payment" button |
| S12 | Record Payment (dialog) | amount, date, method, note, allocation preview |
| S13 | Members and Approvals | pending list with approve/reject, members table |
| S14 | Settings | language, theme, currency, preferences |
| S15 | Audit Log | filters + table |

States required on every screen: loading (skeleton), empty, error with retry, and validation errors under fields.

---

## 11. Non-Functional Requirements

- **Security:** HTTPS (self-signed OK on LAN), JWT validation, authorization policies per role, workspace isolation via query filters, rate-limit login, never log passwords or tokens, parameterized queries only (EF Core).
- **Performance:** list endpoints paged (max 100); stock list under 500 ms for 50k items; indexes as in Section 7.
- **Reliability:** daily automatic database backup (SQL Server job or file copy for SQLite); retry on network failure in the UI (idempotency key header on POST /sales and /payments to prevent double-submit).
- **Accessibility/UX:** full keyboard navigation (Tab order, Enter to add line, Ctrl+S to save, Ctrl+N new), minimum contrast 4.5:1, text scales up to 125%.
- **Testing:** unit tests for BR-1 to BR-8 (especially schedule rounding and payment allocation); integration tests for every API in Section 8; Flutter widget tests for login, sale form, payment dialog in both locales; golden tests for RTL.
- **Packaging:** Flutter `msix` package for installer; backend as Windows Service (`UseWindowsService()`).

---

## 12. Implementation Plan for the AI Agent

Complete each phase fully (code, tests, migration, localization keys) before moving on.

| Phase | Scope | Done when |
| --- | --- | --- |
| 1 Foundation | Solution structure, EF Core, migrations, Serilog, Swagger, error middleware, Flutter project, theme, router, API client, l10n setup with EN/AR switch | App opens, language switches, `/health` returns OK |
| 2 Auth and Workspace | FR-AUTH-1 to 7, API-1 to 11, screens S1, S2, S3, S13 | Host creates workspace, a user requests access, Host approves, user logs in |
| 3 Stock | FR-STK, FR-IN, API-12 to 19, screens S5 to S8 | Stock in raises quantity; movement has name and code |
| 4 Clients | FR-CLI-1, FR-CLI-2, API-23, API-24, screen S10 | Client requires name and phone; phone is unique |
| 5 Sales and Ledger | FR-OUT, FR-CLI-3 to 5, BR-4 to BR-8, API-20 to 29, screens S9, S11, S12 | Sale on installments creates a schedule; payment allocates oldest first |
| 6 Dashboard, Reports, Audit | FR-DASH, FR-AUD, FR-SET, PDF/Excel export, S4, S14, S15 | Dashboard numbers match the ledger |
| 7 Hardening | Tests, performance, backups, installer | All tests green, MSIX builds |

### 12.1 Acceptance Criteria (write these as automated tests)

1. **Insufficient stock:** stock is 3, sale quantity is 5. Result: 422 `STOCK_INSUFFICIENT`, nothing changes.
2. **Installments:** remaining 1000 in 3 installments gives 333.33, 333.33, 333.34 (sum exactly 1000.00).
3. **Payment allocation:** installments of 300 (due Jan) and 300 (due Feb). A payment of 400 makes Jan `Paid` and Feb `Partial` (100 of 300). Client balance drops by 400.
4. **Void sale:** quantity restored, ledger has a reversing credit, schedule items removed, document status `Voided`.
5. **Pending user** cannot log in (message: waiting for approval). After approval, login works.
6. **Arabic:** switching language flips the layout to RTL, all labels are Arabic, validation messages are Arabic, numbers follow the digit setting.
7. **Isolation:** a user from workspace A cannot read any data from workspace B (returns 404).

### 12.2 Definition of Done (every task)

Code compiles with no warnings; tests pass; no hard-coded strings; both ARB files updated; API documented in Swagger; audit log written where required; a short report listing feature IDs completed and assumptions used.

---

## 13. Figma AI Prompt (copy and paste)

> **Prompt for Figma AI / Figma Make**
>
> Design a **Windows desktop application UI** (frame size **1440 x 900**, minimum 1100 x 700) for a **financial workspace app** that manages stock inventory and client accounts. Create a complete, consistent design system and the screens below. The product must work in **English (LTR) and Arabic (RTL)**: produce every main screen in both languages, with the Arabic version fully mirrored (sidebar on the right, text right-aligned, directional icons flipped, numbers and logos not flipped).
>
> **Style:** clean, professional, trustworthy fintech look. Light theme first, plus a dark theme variant. Generous spacing, 8-pt grid, rounded corners (8 px for inputs and buttons, 12 px for cards), subtle shadows, high contrast.
>
> **Design tokens:** Primary `#1F5EFF`; Primary dark `#1648C7`; Success `#16A34A`; Warning `#F59E0B`; Danger `#DC2626`; Background `#F5F7FB`; Surface `#FFFFFF`; Border `#E2E8F0`; Text primary `#0F172A`; Text secondary `#64748B`. Dark: Background `#0B1220`, Surface `#111A2E`, Border `#24304A`, Text `#E5E7EB`. Fonts: **Inter** for English, **IBM Plex Sans Arabic** for Arabic. Type scale: 28 / 22 / 18 / 16 / 14 / 12.
>
> **Components (build as Figma components with variants):** primary, secondary, danger and ghost buttons (default, hover, disabled, loading); text input, number input, money input, dropdown, searchable picker, date picker (each with default, focus, error, disabled); status chips (Paid green, Partial amber, Upcoming blue, Overdue red, Pending gray); KPI card; data table (header, row, hover, selected, pagination, empty state); tabs; dialog; toast; sidebar item (active/inactive); language switcher (EN | AR); avatar.
>
> **Layout:** left sidebar 260 px (icons and labels: Dashboard, Stock, Stock In, Sell, Clients, Members, Audit Log, Settings), top bar with workspace name, search, language switcher, theme toggle, user menu. Content area with page title and primary action at the top end.
>
> **Screens to design:**
>
> 1. **Create Workspace** and 2. **Login:** centered card on a soft gradient background; workspace code, email, password, "Log in" button, "Request access" link, language toggle in the top corner.
> 2. **Request Access / Pending approval** state with an illustration.
> 3. **Dashboard:** 5 KPI cards (stock value, low-stock items, today's sales, receivables, overdue), a "Payments due in 7 days" list, a 30-day sales line chart.
> 4. **Stock List:** search bar, filter chips, table with columns Code, Name, Quantity, Purchase price, Sale price, Status (low-stock chip), actions; "Add item" button; add/edit item dialog.
> 5. **Stock Item Detail:** header with item name and code, price history card, movements table.
> 6. **Stock In:** header form (date, supplier, notes) + editable lines grid (Item with name and code, Quantity, Unit cost, Line total) + totals panel + Save/Cancel.
> 7. **New Sale:** client picker showing name and phone, lines grid (Item name and code, Qty, Unit price, Total), discount, "Paid now", payment method, a **payment plan panel** (single due date or installments: count, first due date, interval, preview table of generated installments), totals panel (Subtotal, Discount, Total, Paid, Remaining highlighted).
> 8. **Clients List:** table with Name, Phone, Total purchases, Remaining, Next due date, Status chip.
> 9. **Client Profile:** header with avatar, name, phone, a large **Remaining balance** figure and a "Record payment" button; 4 tabs: Summary (4 KPI cards + next due), **Account log** (table: date, type, reference, items with name and code, debit, credit, running balance), **Payment schedule** (due date, amount, paid, status chip), Purchases.
> 10. **Record Payment dialog** with amount, date, method, note, and a preview of how the payment is allocated to installments.
> 11. **Members and Approvals:** pending request cards with Approve/Reject buttons and a role selector, plus a members table.
> 12. **Settings:** language, theme, currency, number-digit style.
>
> **Also provide:** empty states, loading skeletons and error states for the tables; auto-layout everywhere; layers named `Screen/Section/Element`; styles for colors, text and effects; variables for tokens; a prototype flow connecting Login, Dashboard, Stock, Sell, Client Profile. Use realistic sample data (Arabic names and phone numbers in the Arabic version, for example client "أحمد محمود", phone "01012345678"; item "زيت محرك", code "A-1024").

---

## 14. Converting the Figma Design to Coded Design (Flutter)

I cannot open your Figma file from this chat, so this section gives the exact conversion method and a ready code foundation. Once the design exists, send the Figma link or screenshots and I can generate each screen from it.

### 14.1 Conversion workflow

1. In Figma, define all colors, text styles and spacing as **variables/styles** (the prompt above does this).
2. Name frames `Screen/<Name>/<Lang>` so each frame maps to one Flutter file.
3. Use Figma **Dev Mode** (or the Figma connector if connected to your Claude) to read spacing, sizes and tokens per frame.
4. Convert tokens first (14.2), then shared components (14.4), then screens in the order of Section 12.
5. Rules for the agent: use layout widgets (`Row`, `Column`, `Expanded`, `Wrap`, `LayoutBuilder`), never absolute pixel positions; use `EdgeInsetsDirectional`; every text comes from `AppLocalizations`; every color comes from `Theme`, never a literal.
6. Compare each finished screen to its Figma frame (EN and AR) and fix spacing differences larger than 4 px.

### 14.2 Design tokens in code

```dart
// lib/app/theme/tokens.dart
import 'package:flutter/material.dart';

class AppColors {
  static const primary = Color(0xFF1F5EFF);
  static const primaryDark = Color(0xFF1648C7);
  static const success = Color(0xFF16A34A);
  static const warning = Color(0xFFF59E0B);
  static const danger = Color(0xFFDC2626);
  static const bgLight = Color(0xFFF5F7FB);
  static const surfaceLight = Color(0xFFFFFFFF);
  static const borderLight = Color(0xFFE2E8F0);
  static const textLight = Color(0xFF0F172A);
  static const textMutedLight = Color(0xFF64748B);
  static const bgDark = Color(0xFF0B1220);
  static const surfaceDark = Color(0xFF111A2E);
  static const borderDark = Color(0xFF24304A);
  static const textDark = Color(0xFFE5E7EB);
}

class AppSpacing {
  static const double xs = 4, sm = 8, md = 16, lg = 24, xl = 32;
  static const double radiusInput = 8, radiusCard = 12;
}
```

```dart
// lib/app/theme/app_theme.dart
import 'package:flutter/material.dart';
import 'tokens.dart';

ThemeData buildTheme({required Brightness brightness, required Locale locale}) {
  final dark = brightness == Brightness.dark;
  final font = locale.languageCode == 'ar' ? 'IBMPlexSansArabic' : 'Inter';
  final scheme = ColorScheme.fromSeed(
    seedColor: AppColors.primary,
    brightness: brightness,
  ).copyWith(
    primary: AppColors.primary,
    error: AppColors.danger,
    surface: dark ? AppColors.surfaceDark : AppColors.surfaceLight,
  );
  return ThemeData(
    useMaterial3: true,
    colorScheme: scheme,
    fontFamily: font,
    scaffoldBackgroundColor: dark ? AppColors.bgDark : AppColors.bgLight,
    cardTheme: CardThemeData(
      elevation: 0,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(AppSpacing.radiusCard),
        side: BorderSide(color: dark ? AppColors.borderDark : AppColors.borderLight),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(AppSpacing.radiusInput),
      ),
    ),
  );
}
```

### 14.3 App shell with localization and RTL

```dart
// lib/app/app.dart
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../l10n/app_localizations.dart';
import 'router.dart';
import 'theme/app_theme.dart';

final localeProvider = StateProvider<Locale>((_) => const Locale('en'));
final themeModeProvider = StateProvider<ThemeMode>((_) => ThemeMode.light);

class App extends ConsumerWidget {
  const App({super.key});
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final locale = ref.watch(localeProvider);
    return MaterialApp.router(
      routerConfig: ref.watch(routerProvider),
      locale: locale,
      supportedLocales: const [Locale('en'), Locale('ar')],
      localizationsDelegates: const [
        AppLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      themeMode: ref.watch(themeModeProvider),
      theme: buildTheme(brightness: Brightness.light, locale: locale),
      darkTheme: buildTheme(brightness: Brightness.dark, locale: locale),
    );
  }
}
```

`l10n.yaml`:

```yaml
arb-dir: lib/l10n
template-arb-file: app_en.arb
output-localization-file: app_localizations.dart
```

### 14.4 Shared components the agent must create first

`AppButton`, `AppTextField`, `MoneyField`, `SearchablePicker`, `StatusChip`, `KpiCard`, `AppDataTable`, `AppDialog`, `EmptyState`, `ErrorState`, `LoadingSkeleton`, `SidebarShell`, `LanguageSwitcher`. Each must support LTR and RTL, light and dark, and take its styling only from the theme.

### 14.5 Backend starter (C#) for the two critical rules

```csharp
// Installment generation (BR-6)
public static IReadOnlyList<(DateOnly Due, decimal Amount)> BuildSchedule(
    decimal remaining, int count, DateOnly firstDue, Func<DateOnly, DateOnly> next)
{
    var each = Math.Round(remaining / count, 2, MidpointRounding.AwayFromZero);
    var list = new List<(DateOnly, decimal)>();
    var due = firstDue;
    for (var i = 1; i <= count; i++)
    {
        var amount = i == count ? remaining - each * (count - 1) : each;
        list.Add((due, amount));
        due = next(due);
    }
    return list;
}

// Payment allocation (BR-7)
public static decimal Allocate(IEnumerable<PaymentScheduleItem> items, decimal payment,
    List<PaymentAllocation> output)
{
    foreach (var item in items.OrderBy(i => i.DueDate).Where(i => i.PaidAmount < i.Amount))
    {
        if (payment <= 0) break;
        var apply = Math.Min(payment, item.Amount - item.PaidAmount);
        item.PaidAmount += apply;
        output.Add(new PaymentAllocation { ScheduleItemId = item.Id, Amount = apply });
        payment -= apply;
    }
    return payment; // leftover becomes client credit
}
```

---

## 15. Open Questions for the Owner

1. Does "stock" mean goods inventory or securities (shares)? Assumption A1 treats it as goods.
2. Single PC, or several PCs on a LAN using one server? This affects the database choice.
3. Do you need invoices printed on paper, and in which size (A4 or receipt)?
4. Should clients be able to pay in a different currency than the workspace currency?
5. Should the app send payment reminders (SMS/WhatsApp) before due dates?

---

## 16. UML Diagrams (text source for the AI agent)

The sources below are PlantUML and Mermaid text, so an agent can read them, generate code from them, and render them at plantuml.com or mermaid.live. Keep them in the repo under `docs/uml/` and update them with every model change.

### 16.1 Use Case Diagram

```plantuml
@startuml
left to right direction
actor "Host" as Host
actor "Admin" as Admin
actor "Staff" as Staff
Admin --|> Staff
Host --|> Admin

rectangle "Financial Workspace (Desktop App)" {
  usecase "Create workspace" as UC1
  usecase "Log in" as UC2
  usecase "Request access" as UC3
  usecase "Approve / reject user" as UC4
  usecase "Manage members and roles" as UC5
  usecase "Manage stock items (name, code, prices)" as UC6
  usecase "Enter stock (Stock In)" as UC7
  usecase "Sell stock" as UC8
  usecase "Create installment plan" as UC9
  usecase "Manage clients (name, phone)" as UC10
  usecase "View client profile and logs" as UC11
  usecase "Record client payment" as UC12
  usecase "Void transaction" as UC13
  usecase "Edit prices" as UC14
  usecase "View dashboard and reports" as UC15
  usecase "View audit log" as UC16
  usecase "Switch language (EN / AR)" as UC17
}

Host --> UC1
Staff --> UC2
Staff --> UC3
Staff --> UC6
Staff --> UC7
Staff --> UC8
Staff --> UC10
Staff --> UC11
Staff --> UC12
Staff --> UC17
Admin --> UC4
Admin --> UC5
Admin --> UC13
Admin --> UC14
Admin --> UC15
Admin --> UC16
UC8 .> UC9 : <<extend>>
UC8 .> UC10 : <<include>>
UC12 .> UC11 : <<include>>
@enduml
```

### 16.2 Class Diagram (Domain Model)

```plantuml
@startuml
skinparam classAttributeIconSize 0

enum Role { Host\nAdmin\nStaff }
enum UserStatus { Pending\nActive\nRejected\nDisabled }
enum MovementDirection { In\nOut }
enum DocumentStatus { Posted\nVoided }
enum LedgerType { Sale\nPayment\nAdjustment\nVoid }
enum InstallmentStatus { Upcoming\nDueToday\nOverdue\nPaid\nPartial }

class Workspace {
  +Guid Id
  +string Name
  +string Code
  +string CurrencyCode
  +Guid HostUserId
}

class User {
  +Guid Id
  +string FullName
  +string Email
  -string PasswordHash
  +Role Role
  +UserStatus Status
  +string PreferredLanguage
  +Approve(Role role)
  +Reject(string reason)
  +Disable()
}

class StockItem {
  +Guid Id
  +string Code
  +string NameEn
  +string NameAr
  +string Unit
  +decimal PurchasePrice
  +decimal SalePrice
  +decimal QuantityOnHand
  +decimal LowStockThreshold
  +bool IsArchived
  +Increase(decimal qty)
  +Decrease(decimal qty)
  +IsLowStock() bool
}

class StockPriceHistory {
  +decimal OldPurchasePrice
  +decimal NewPurchasePrice
  +decimal OldSalePrice
  +decimal NewSalePrice
  +DateTime ChangedAtUtc
}

class StockInDocument {
  +Guid Id
  +string Number
  +DateTime DateUtc
  +string SupplierName
  +decimal TotalCost
  +DocumentStatus Status
  +Post()
  +Void()
}

class StockInLine {
  +decimal Quantity
  +decimal UnitCost
  +string ItemCode
  +string ItemName
}

class SaleDocument {
  +Guid Id
  +string Number
  +DateTime DateUtc
  +decimal Subtotal
  +decimal Discount
  +decimal Total
  +decimal PaidNow
  +decimal Remaining
  +DocumentStatus Status
  +Post()
  +Void()
}

class SaleLine {
  +decimal Quantity
  +decimal UnitPrice
  +string ItemCode
  +string ItemName
  +LineTotal() decimal
}

class StockMovement {
  +Guid Id
  +MovementDirection Direction
  +decimal Quantity
  +decimal UnitPrice
  +string ItemCode
  +string ItemName
  +DateTime DateUtc
}

class Client {
  +Guid Id
  +string Name
  +string Phone
  +string Phone2
  +string Address
  +Balance() decimal
  +NextDue() PaymentScheduleItem
}

class ClientLedgerEntry {
  +LedgerType Type
  +string ReferenceNumber
  +decimal Debit
  +decimal Credit
  +decimal BalanceAfter
  +DateTime DateUtc
}

class PaymentScheduleItem {
  +int InstallmentNo
  +Date DueDate
  +decimal Amount
  +decimal PaidAmount
  +Status(Date today) InstallmentStatus
}

class Payment {
  +Guid Id
  +decimal Amount
  +string Method
  +DateTime DateUtc
  +DocumentStatus Status
}

class PaymentAllocation {
  +decimal Amount
}

class AuditLog {
  +string Action
  +string EntityType
  +Guid EntityId
  +string DetailsJson
  +DateTime CreatedAtUtc
}

Workspace "1" *-- "many" User
Workspace "1" *-- "many" StockItem
Workspace "1" *-- "many" Client
User --> Role
User --> UserStatus
StockItem "1" *-- "many" StockPriceHistory
StockInDocument "1" *-- "1..*" StockInLine
SaleDocument "1" *-- "1..*" SaleLine
StockInLine "many" --> "1" StockItem
SaleLine "many" --> "1" StockItem
StockInDocument "1" --> "many" StockMovement : generates
SaleDocument "1" --> "many" StockMovement : generates
StockMovement "many" --> "1" StockItem
StockMovement --> MovementDirection
SaleDocument "many" --> "1" Client
SaleDocument "1" *-- "0..*" PaymentScheduleItem
Client "1" *-- "many" PaymentScheduleItem
Client "1" *-- "many" ClientLedgerEntry
Client "1" *-- "many" Payment
Payment "1" *-- "1..*" PaymentAllocation
PaymentAllocation "many" --> "1" PaymentScheduleItem
ClientLedgerEntry --> LedgerType
PaymentScheduleItem ..> InstallmentStatus
User "1" --> "many" AuditLog : performs
@enduml
```

### 16.3 Class Diagram (Application and Service Layer)

```plantuml
@startuml
interface IAuthService {
  +Login(workspaceCode, email, password) AuthResult
  +RequestAccess(dto) Result
  +Approve(userId, role) Result
  +Refresh(token) AuthResult
}
interface IStockService {
  +CreateItem(dto) StockItemDto
  +PostStockIn(dto) StockInDto
  +VoidStockIn(id) Result
}
interface ISalesService {
  +PostSale(dto) SaleDto
  +VoidSale(id) Result
}
interface IClientAccountService {
  +RecordPayment(clientId, dto) PaymentDto
  +GetSummary(clientId) ClientSummaryDto
  +GetLedger(clientId, range) Page
  +GetSchedule(clientId) List
}
class ScheduleBuilder {
  +Build(remaining, count, firstDue, interval) List
}
class PaymentAllocator {
  +Allocate(items, amount) AllocationResult
}
interface IUnitOfWork {
  +BeginTransaction()
  +SaveChanges()
}
interface IAuditService {
  +Write(action, entity, details)
}
class AuthService
class StockService
class SalesService
class ClientAccountService
class AppDbContext

AuthService ..|> IAuthService
StockService ..|> IStockService
SalesService ..|> ISalesService
ClientAccountService ..|> IClientAccountService
SalesService --> ScheduleBuilder
SalesService --> IStockService
SalesService --> IUnitOfWork
ClientAccountService --> PaymentAllocator
ClientAccountService --> IUnitOfWork
StockService --> IUnitOfWork
AuthService --> IUnitOfWork
SalesService --> IAuditService
ClientAccountService --> IAuditService
AppDbContext ..|> IUnitOfWork
@enduml
```

### 16.4 Sequence Diagram: Sell Stock on Installments

```plantuml
@startuml
actor Staff
participant "Flutter UI" as UI
participant "SalesController" as API
participant SalesService
participant StockService
participant ScheduleBuilder
database DB

Staff -> UI : choose client, add lines, set plan
UI -> API : POST /api/v1/sales
API -> SalesService : PostSale(dto)
SalesService -> DB : begin transaction
SalesService -> StockService : check and decrease quantities
StockService -> DB : update StockItem, insert StockMovement(Out)
alt stock not enough
  StockService --> SalesService : STOCK_INSUFFICIENT
  SalesService -> DB : rollback
  SalesService --> UI : 422 localized error
else stock ok
  SalesService -> DB : insert SaleDocument and SaleLines
  SalesService -> DB : insert ledger debit (total)
  opt paidNow > 0
    SalesService -> DB : insert ledger credit (paidNow)
  end
  opt remaining > 0
    SalesService -> ScheduleBuilder : Build(remaining, count, firstDue)
    ScheduleBuilder --> SalesService : installments
    SalesService -> DB : insert PaymentScheduleItems
  end
  SalesService -> DB : insert AuditLog, commit
  SalesService --> API : SaleDto
  API --> UI : 201 Created
  UI --> Staff : show invoice and client balance
end
@enduml
```

### 16.5 Sequence Diagram: Login with Admin Approval

```plantuml
@startuml
actor NewUser
actor Admin
participant UI
participant AuthController
database DB

NewUser -> UI : request access (workspace code, name, email, password)
UI -> AuthController : POST /auth/request-access
AuthController -> DB : insert User(status = Pending)
NewUser -> UI : try to log in
UI -> AuthController : POST /auth/login
AuthController --> UI : 403 pending approval
Admin -> UI : open Members and Approvals
UI -> AuthController : POST /users/{id}/approve (role)
AuthController -> DB : status = Active, audit log
NewUser -> UI : log in again
UI -> AuthController : POST /auth/login
AuthController --> UI : accessToken + refreshToken
@enduml
```

### 16.6 Entity Relationship Diagram (Mermaid)

```mermaid
erDiagram
  WORKSPACE ||--o{ USER : has
  WORKSPACE ||--o{ STOCK_ITEM : owns
  WORKSPACE ||--o{ CLIENT : owns
  STOCK_ITEM ||--o{ STOCK_MOVEMENT : moves
  STOCK_ITEM ||--o{ STOCK_PRICE_HISTORY : tracks
  STOCK_IN_DOCUMENT ||--|{ STOCK_MOVEMENT : generates
  SALE_DOCUMENT ||--|{ STOCK_MOVEMENT : generates
  CLIENT ||--o{ SALE_DOCUMENT : buys
  CLIENT ||--o{ CLIENT_LEDGER_ENTRY : logs
  CLIENT ||--o{ PAYMENT : pays
  SALE_DOCUMENT ||--o{ PAYMENT_SCHEDULE_ITEM : schedules
  PAYMENT ||--|{ PAYMENT_ALLOCATION : allocates
  PAYMENT_SCHEDULE_ITEM ||--o{ PAYMENT_ALLOCATION : receives
  USER ||--o{ AUDIT_LOG : performs
```

### 16.7 Deployment Diagram (Desktop)

```plantuml
@startuml
node "Windows PC (Desktop App)" {
  component "Flutter Windows App\n(UI, EN/AR)" as UI
  component "ASP.NET Core API\n(Windows Service, localhost:5080)" as API
  database "SQLite or SQL Server" as DB
}
UI --> API : HTTPS / JSON (localhost)
API --> DB : EF Core
@enduml
```

---

## 17. Packaging as a Windows Desktop App

The UI is already a native **Flutter Windows desktop app** (`flutter create --platforms=windows`). Two supported modes:

| Mode | When to use | How it runs |
| --- | --- | --- |
| **A. Single PC (default)** | One workstation | The installer installs the Flutter app and the ASP.NET Core API as a Windows Service on `localhost`. Database: SQLite file in `%ProgramData%\FinanceApp\`. |
| **B. Office LAN** | Several PCs | The API and SQL Server run on one server PC. Each desktop app stores the server URL in Settings. |

**Build steps (agent must script these)**

1. `flutter build windows --release` creates `build\windows\x64\runner\Release\`.
2. `dotnet publish src/FinanceApp.Api -c Release -r win-x64 --self-contained true -o publish\api` (no .NET install needed on the user PC).
3. In `Program.cs` call `builder.Host.UseWindowsService()` and bind Kestrel to `https://localhost:5080`.
4. Build the installer with **Inno Setup** (or MSIX with the `msix` package): copy both folders, register and start the service (`sc create FinanceAppApi binPath= ... start= auto`), create Start Menu and Desktop shortcuts, and install the Arabic font files.
5. First launch: the app checks `GET /health`; if the API is down it shows a localized error with a "Retry" button.

**Desktop behaviors to implement (`window_manager`)**

- Minimum size 1100x700, remember size and position, maximize on first run.
- Single instance only (second launch focuses the first window).
- Keyboard shortcuts: Ctrl+N new document, Ctrl+S save, Ctrl+F search, F5 refresh, Esc closes dialogs.
- Optional system-tray icon and a notification for payments due today (phase 6).
- Auto-backup of the SQLite file daily and a manual "Backup now" button in Settings.
- Optional auto-update check against a version file (phase 7).
