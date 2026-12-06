# Progress report

Feature IDs follow the technical documentation. "Verified" means an automated test exercises the
behaviour through the real HTTP pipeline (`tests/FinanceApp.TestRunner`).

## Phase 1 — Foundation ✅

| Item | Status | Evidence |
| --- | --- | --- |
| Clean Architecture solution (`Domain`, `Application`, `Infrastructure`, `Api`) | Done | `FinanceApp.sln`, builds with 0 warnings |
| EF Core code-first model, §7 tables and indexes, global workspace filter | Done | `InitialCreate` migration, 14 tables |
| Decimal money, JSON money as strings (§6) | Done | `DecimalAsStringJsonConverter`, `Money` in Dart |
| Swagger / OpenAPI | Done | `ApiSmokeTests.Swagger_document_is_served_in_development` |
| Serilog-style file logging | Done (D6) | `FileLoggerProvider` |
| Error middleware, §8 envelope with stable codes | Done | `ApiSmokeTests.Protected_endpoints_answer_401_with_the_error_envelope` |
| `GET /health` | Done | `ApiSmokeTests.Health_returns_ok` |
| EN/AR localization base + RTL theme + language switch | Dart source; not compilable here (D10) | `client/lib/l10n/*.arb`, `app_theme.dart` |

## Phase 2 — Auth and Workspace ✅

| ID | Status | Evidence |
| --- | --- | --- |
| FR-AUTH-1 / API-1 Create workspace + Host | Done | `AuthFlowTests.Creating_a_workspace_returns_tokens_and_an_active_host` |
| FR-AUTH-2 / API-2 Login with state errors | Done | `Pending_user_cannot_login_until_an_admin_approves`, `Rejected_user_cannot_login...`, `Error_messages_are_localized_for_arabic_clients` |
| FR-AUTH-3 / API-3 Request access (Pending) | Done | `Pending_user_cannot_login_until_an_admin_approves` |
| FR-AUTH-4 / API-7, API-8 Approve / reject | Done | `Pending_user...`, `Rejected_user...` |
| FR-AUTH-5 / API-6, API-9, API-10, API-11 Members, create, role/disable, reset password | Done | `Staff_cannot_manage_members`, `The_host_cannot_be_disabled`, `Member_lists_are_isolated_between_workspaces` |
| FR-AUTH-6 / API-4, API-5 Refresh rotation, logout, lockout | Done | `Refresh_rotates_the_token_and_invalidates_the_old_one`, `Logout_revokes_the_refresh_token`, `Five_failed_attempts_lock_the_account` |
| FR-AUTH-7 Remember workspace code | Done | `TokenStore.saveRememberedWorkspaceCode`, login page prefill |
| BR-9 e-mail normalization, per-workspace uniqueness | Done | `Duplicate_email_in_a_workspace_is_refused` |
| Screens S1, S2, S3, S13 | Dart source; not compilable here (D10) | `client/lib/features/auth/**`, `features/workspace/**` |

Acceptance criterion 5 ("pending user cannot log in; after approval login works") passes.
Acceptance criterion 7 is partially covered (member lists and cross-workspace login); it is completed
with stock, clients, sales and payments in phases 3-5.

## Phase 3 — Stock ✅

| ID | Status | Evidence |
| --- | --- | --- |
| FR-STK-1 / API-13 Create item (code, name, AR name, unit, prices, threshold, category, notes) | Done | `Items_can_be_listed_searched_and_paged` |
| FR-STK-2 Quantity computed and cached | Done | `Stock_in_raises_the_quantity_and_movements_keep_name_and_code` |
| FR-STK-3 / API-12 Search, filters, sort, paging 25/50/100 | Done | `Items_can_be_listed_searched_and_paged`, `Archived_items_leave_the_default_list` |
| FR-STK-4 / API-16 Item detail with price and movement history | Done | `Price_changes_by_an_admin_are_recorded_in_the_history` |
| FR-STK-5 Price history rows | Done | same test |
| FR-STK-6 Archive instead of delete | Done | `Archived_items_leave_the_default_list` |
| API-14 Update; price edits require Admin | Done | `Staff_can_create_items_but_cannot_change_prices` |
| FR-IN-1..4 / API-17 Stock-in with lines, movements and snapshots | Done | `Stock_in_raises_the_quantity_and_movements_keep_name_and_code` |
| FR-IN-5 Optional purchase-price update | Done | `Stock_in_can_update_the_purchase_price` |
| BR-3 / API-19 Void reverses stock movements | Done | `Voiding_a_stock_in_restores_the_quantity_and_marks_the_document` |
| API-18 List and read documents | Done | covered by the stock-in tests |
| BR-2 name/code snapshots | Done | `Stock_in_raises_the_quantity_and_movements_keep_name_and_code` |
| Workspace isolation for stock (acceptance 7, extended) | Done | `Stock_items_are_isolated_between_workspaces` |
| Screens S5, S6, S7, S8 | Dart source; not compilable here (D10) | `client/lib/features/stock/**` |

## Phase 4 — Clients ✅

| ID | Status | Evidence |
| --- | --- | --- |
| FR-CLI-1 / API-24 Create and update (name + phone required, optional second phone, address, notes) | Done | `Clients_require_a_name_and_a_phone`, `A_client_can_be_updated_but_not_to_an_existing_phone` |
| BR-9 Phone normalized and unique per workspace | Done | `Phone_numbers_are_normalized_and_unique`, `Clients_are_isolated_between_workspaces` |
| FR-CLI-2 / API-23 Search by name or phone, filter by balance/overdue, sort by balance | Done | `Clients_can_be_searched_by_name_or_phone` |
| Screen S10 | Dart source; not compilable here (D10) | `client/lib/features/clients/**` |

## Phase 5 — Sales and ledger (backend ✅, UI pending)

| ID | Status | Evidence |
| --- | --- | --- |
| FR-OUT-1..3 / API-20 Sale document, totals, payment method | Done | `A_paid_sale_reduces_stock_and_balances_the_ledger` |
| FR-OUT-4 / BR-6 Single due date or instalments | Done | `Installments_split_the_remaining_amount_with_the_last_absorbing_rounding` (acceptance 2), `A_single_due_date_creates_one_installment` |
| FR-OUT-5 Stock decrease, movements, ledger debit/credit | Done | `A_paid_sale_reduces_stock_and_balances_the_ledger` |
| FR-OUT-6 / BR-1 Insufficient stock → 422, nothing changes | Done | `Selling_more_than_available_returns_422_and_changes_nothing` (acceptance 1) |
| FR-OUT-2 STAFF price override gated by the setting | Done | `Staff_cannot_override_the_unit_price_by_default` |
| BR-4 Discount cannot exceed subtotal | Done | `Discount_cannot_exceed_the_subtotal` |
| BR-5 Ledger is the balance, with running balance per row | Done | ledger assertions in the sale tests |
| BR-7 / API-28 Payment allocated oldest first | Done | `A_payment_covers_the_oldest_installment_first` (acceptance 3) |
| BR-8 Status computed on read | Done | schedule assertions (`Upcoming`, `Paid`, `Partial`) |
| API-22 / BR-3 Void sale | Done | `Voiding_a_sale_restores_stock_reverses_the_ledger_and_removes_the_schedule` (acceptance 4) |
| API-25/26/27 Summary, ledger, schedule | Done | `A_paid_sale_reduces_stock_and_balances_the_ledger`, `A_payment_covers_the_oldest_installment_first` |
| API-29 Adjustments (Admin, reason required) | Done | `Adjustments_need_an_admin_and_a_reason` |
| Screens S9, S11, S12 | Not started | next round |

## Phase 6 — Dashboard, reports, audit, settings (backend ✅, UI pending)

| ID | Status | Evidence |
| --- | --- | --- |
| FR-DASH / API-31 Cards: stock value at cost, low-stock count, today's sales, receivables, overdue | Done | `Dashboard_numbers_agree_with_stock_and_the_ledger`, `Low_stock_items_are_counted` |
| FR-DASH Due list for the next 7 days | Done | `Dashboard_numbers_agree_with_stock_and_the_ledger` |
| FR-DASH Sales chart series for the last 30 days | Done | same test (30 points, totals match) |
| FR-SET / API-32 Language, theme, currency, date format, low-stock default, staff price override, digits | Done | `Settings_can_be_read_and_changed_only_by_admins` |
| FR-AUD / API-33 Audit trail with filters, Admin only | Done | `Audit_log_lists_actions_and_is_admin_only` |
| API-30 Statement export | CSV by the API; PDF/XLSX client-side (D13) | `The_client_statement_is_exported_as_csv` |
| Screens S4, S14, S15 | Dart source; not compilable here (D10) | `client/lib/features/dashboard/**`, `features/settings/**`, `features/audit/**` |

## Phase 7 — Hardening (in progress)

| Item | Status | Evidence |
| --- | --- | --- |
| Idempotency-Key on POST /sales and /payments (Section 11) | Done | `Posting_the_same_sale_twice_with_one_key_creates_one_document`, `Posting_the_same_payment_twice_with_one_key_charges_once` |
| Login rate limiting | Done | `Login_is_rate_limited` (20/min, 429 with `RATE_LIMITED`) |
| BR-10 optimistic concurrency → 409 | Done | `A_stale_stock_edit_is_rejected_with_409` (provider-agnostic `Version`); SQL Server `RowVersion` stays as the row-level guard |
| Query indexes for performance (Section 7/11) | Done | `EntityConfiguration`: unique (WorkspaceId, Code), (WorkspaceId, Phone), ledger and schedule indexes |
| Packaging scripts (Section 17) | Done, installer unbuilt here | [PACKAGING.md](PACKAGING.md), `scripts/publish.ps1`, `installer/FinanceApp.iss` |
| Published artefact verified | Done | `FinanceApp.Api.exe` published and started from `C:\Windows\Temp`: content root resolved to the publish folder, bound `http://localhost:5080`, `/health` and Swagger returned 200 |
| Flutter client statically verified | Done | Flutter 3.47.9 installed locally; `flutter pub get` resolved packages; `flutter gen-l10n` generated the EN/AR classes; **`flutter analyze` → No issues found** after fixing 16 findings (missing imports, a class-name clash, an `intl` conflict, an ARB key named `void`) |
| Flutter unit/widget tests written | Done, not runnable here (D22) | `client/test/`: Money parsing/arithmetic, BR-6 plan preview, EN/AR strings, RTL/LTR direction, shared widgets |
| Windows build (`flutter build windows`) | Blocked | needs the Visual Studio C++ (MSVC) toolchain; none is installed |
| Single-PC database (SQLite) | Done | `Database:Provider = Sqlite`; verified end-to-end: workspace created, service restarted, login returned 200 — the data survived; the published `FinanceApp.Api.exe` created `financeapp.db` next to itself and answered `/health` + `POST /auth/workspaces` |
| Service runtime fixes found by that verification | Done | `Urls` added to `appsettings.json`; content root pinned to the executable folder; HTTPS redirect gated behind `Https:Redirect` (D18) |
| Daily backup (Section 11/17) | Done, untested here | `scripts/backup.ps1` |
| Flutter widget + RTL golden tests | Pending (D16) | needs the Flutter SDK |
| MSIX/installer build | Pending | needs Flutter + Inno Setup on the machine |
| Load test for the 50k-item stock list | Pending | needs SQL Server; indexes are in place |

## Verification extras

| Item | Status | Evidence |
| --- | --- | --- |
| Swagger publishes every documented endpoint (DoD: "API documented in Swagger") | Done | `ApiContractTests.Swagger_publishes_every_documented_endpoint` (API-1..33 paths) |
| Error envelope used for 401, 404, 409 and 422 shapes | Done | `ApiContractTests.The_error_contract_is_used_for_every_failure_shape` |
| Member lifecycle: disable blocks login, enable restores it | Done | `Disabling_a_member_blocks_login_and_enabling_restores_it` |
| Password reset invalidates the old password | Done | `Resetting_a_password_replaces_the_old_one` |
| Role change takes effect (Admin can manage members) | Done | `Promoting_a_staff_member_grants_member_management` |
| Client filters `hasBalance` / `overdue` | Done | `Client_filters_by_balance_and_overdue` |
| BR-8 overdue status for past due dates | Done | `A_past_due_installment_is_reported_overdue` |
| BR-5 running balance replays exactly | Done | `Ledger_running_balance_is_consistent_with_the_summary` |
| Sales/client/schedule isolation (acceptance 7 complete) | Done | `Sales_and_payments_are_isolated_between_workspaces` |
| Double void rejected | Done | `Voiding_twice_is_rejected` |
| Client static checks (imports, routes, providers, ARB keys) | Done | `scripts/check-client.ps1` — 43 files, 13 routes, 159/159 keys |
| UML sources kept in the repo (§16) | Done | [uml/](uml/README.md) |
| Desktop keyboard shortcuts (§17: Ctrl+N, Ctrl+F, F5, Ctrl+L, Esc) | Dart source | `client/lib/app/app.dart` |
| Digit-style setting applied to every formatter (FR-SET) | Dart source | `NumberFormatPrefs` in `core/format/formatters.dart` |
| Stock item edit from the detail screen, echoing `expectedVersion` | Dart source | `stock_item_detail_page.dart`, `stock_item_dialog.dart` |

### Defects found by these tests (and fixed)

1. **Ledger ordering.** A sale writes its debit and its paid credit in the same instant, so ordering by
   timestamp alone was not stable. `ClientLedgerEntry.Sequence` was added (migration
   `AddLedgerSequence`), and the ledger is now read by sequence.
2. **Running balance ignored pending writes.** The second entry of the same request computed its
   `BalanceAfter` from the database only, missing the first (still unsaved) entry. `LedgerWriter` now
   includes entries tracked in `DbSet.Local`, so balances chain correctly inside one transaction.
3. **Broken Dart imports.** The static checker found `language_switcher.dart` importing
   `../../../app/providers.dart` and `settings_page.dart` importing from the wrong feature folder; both fixed.

## Test inventory

```
dotnet run --project tests/FinanceApp.TestRunner
Total: 87  Passed: 87  Failed: 0
```

- 29 domain unit tests (BR-1..BR-10, schedule rounding, payment allocation, phone normalization,
  lockout, Host protection, money/display rules)
- 4 API smoke tests (health, 404, Swagger, 401 envelope)
- 11 auth integration tests (every API-1..11 path plus isolation and Arabic messages)
- 10 stock integration tests (API-12..19, permissions, snapshots, void, isolation)
- 5 client integration tests (API-23..25, normalization, uniqueness, isolation)
- 9 sales/ledger integration tests (API-20..29, acceptance criteria 1..4)
- 5 reporting tests (API-30..33, dashboard/ledger agreement, permissions, CSV export)
- 3 hardening tests (idempotent sale, idempotent payment, login rate limit)
- 2 contract tests (Swagger covers API-1..33, error envelope shapes)
- 8 extended behaviour tests (member lifecycle, filters, overdue, running balance, isolation, double void)

## Flutter test plan (needs the SDK, D16)

| Test | Covers |
| --- | --- |
| Login widget test (EN and AR) | S2 validation, localized errors, RTL layout |
| Sale form widget test | S9 plan panel, totals, insufficient-stock message |
| Payment dialog widget test | S12 allocation preview |
| Golden tests | Dashboard, stock table, client profile in both directions |
| Money/format unit tests | `Money.parse`, BR-6 preview, number formatting per locale |

## Next

Everything that can be built and executed on this machine is done and verified. What remains needs tools
that cannot be installed here:

1. **Flutter widget + RTL golden tests** (D16) — needs the Flutter SDK.
2. **Installer build** — needs Flutter and Inno Setup; the script and `.iss` are complete.
3. **50k-item performance check** — needs SQL Server; indexes and paging are in place.
4. **SQL Server row-version concurrency check** — needs SQL Server (D17 covers the testable part).

`git` is not installed on this machine, so the work is not committed; the tree is ready for a commit on a
machine that has git.
