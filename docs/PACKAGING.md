# Packaging and deployment

Section 17 of the technical documentation defines two deployment modes:

| Mode | When | How it runs |
| --- | --- | --- |
| **A. Single PC** (default) | One workstation | Flutter client and API run on the PC; API listens on loopback; SQLite data stays in `%ProgramData%\FinancialWorkspace` for installed builds |
| **B. Office LAN** | Several PCs | Optional future deployment with an API and SQL Server on a server PC |

Everything below is scripted. This machine cannot run the Flutter or installer steps (no SDK, no Inno
Setup); see [DECISIONS.md](DECISIONS.md).

## Readiness status (verified from this repo)

| Check | Result |
| --- | --- |
| `dotnet publish src\FinanceApp.Api -c Release -r win-x64 -o publish\api -m:1` | ✅ produces `FinanceApp.Api.exe`, `appsettings.json` and all dependencies |
| Starting the published `FinanceApp.Api.exe` from a foreign working directory | ✅ content root resolves to the publish folder |
| Listening address | ✅ `http://localhost:5080` (from `Urls` in `appsettings.json`) |
| `GET /health` and `GET /swagger/v1/swagger.json` against the published exe | ✅ 200 |
| Self-contained publish on this machine | ❌ runtime packs are not in the offline cache (`NETSDK1112`); `publish.ps1` falls back to framework-dependent and warns |
| Flutter build, installer compile | ❌ not runnable here (no Flutter SDK, no Inno Setup) |

## What you still need before you can hand a client an .exe

1. **A build machine with the toolchain** — Flutter SDK + Visual Studio 2022 "Desktop development with
   C++", .NET SDK, Inno Setup 6, and network access for the first `nuget restore` / `flutter pub get`.
2. **Fonts (optional but part of the design)** — put `Inter-*.ttf` and `IBMPlexSansArabic-*.ttf` in
   `client/assets/fonts/` and re-enable the commented `fonts:` block in `client/pubspec.yaml`. Without
   them the app uses the system font; nothing breaks.
3. **Application icon** — an `.ico` for the installer and the Windows runner. Not in the repo yet; Inno
   Setup uses its default icon until you add one and reference it with `SetupIconFile`.
4. **Change the JWT signing key** in `src/FinanceApp.Api/appsettings.json` (`Jwt:SigningKey`) before you
   ship; the file currently holds a placeholder.
5. **Database** — the single-PC install uses SQLite by default and needs no database server. The file is
   `%LOCALAPPDATA%\FinancialWorkspace\financeapp.db`. SQL Server remains an optional configuration for
   a future LAN deployment.
6. **HTTPS (optional)** — the service binds loopback HTTP on 5080. For HTTPS, install a certificate and
   set `Https:Redirect` to `true`; then point the client's `API_BASE_URL` at `https://localhost:5080`.
7. **Code signing certificate (optional)** — unsigned installers trigger SmartScreen warnings. Sign both
   `FinancialWorkspace-1.0.0-setup.exe` and `FinanceApp.Api.exe` with `signtool`.
8. **A verified acceptance run** on a clean Windows VM: install, client starts API, login EN + AR, create
   stock → sell → pay → statements (the checklist at the end of this file).

Build command once those are in place:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
# -> publish\api, publish\app, publish\FinancialWorkspace-1.0.0-setup.exe
```

## Android (APK) — why this repo cannot simply be built as one

The document targets a **Windows desktop** product. An APK is possible, but it is a different deployment,
not a different build flag:

| Topic | Windows (current) | Android (would need) |
| --- | --- | --- |
| API | launched by the Windows desktop client on `127.0.0.1:5080` | ASP.NET Core cannot run inside an APK; the API must be hosted on a server/cloud with HTTPS and a public or VPN endpoint |
| Client | `window_manager`, 1100×700 sidebar shell, desktop data tables | mobile layout: drawer navigation, card lists instead of tables, touch targets; `window_manager` removed |
| Config | base URL fixed to `127.0.0.1:5080` | a server-URL setting + TLS, plus CORS on the API for the app origin |
| Packaging | Inno Setup `.exe` | `flutter build apk --release` (or App Bundle), signed with a keystore, distributed outside Play or through it |
| Reusable | — | the whole API, the domain rules, the ARB translations, the Riverpod/dio structure |

Rough shape of the work: host the API (any Windows/Linux VM with .NET runtime + SQL Server/SQLite),
add a settings-driven base URL and CORS to the API, add a mobile presentation layer reusing the existing
`data/` and `domain/` folders, then build and sign the APK. The backend needs no business-logic changes.

## Prerequisites (build machine)

| Tool | Why |
| --- | --- |
| Flutter SDK (stable) with Windows desktop enabled | Builds `client/` |
| Visual Studio 2022 with **Desktop development with C++** | Flutter Windows toolchain (MSVC) |
| .NET SDK (10 on this machine, 8 per the document) | Builds the API |
| Inno Setup 6 (`iscc.exe` on PATH) | Builds the installer |

## Build

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

The script:

1. `dotnet publish src\FinanceApp.Api -c Release -r win-x64 --self-contained true -o publish\api`
   — self-contained, so no .NET runtime is needed on the target PC.
2. `flutter create --platforms=windows .` (only the first time), `flutter pub get`, `flutter gen-l10n`,
   `flutter build windows --release`, then copies `build\windows\x64\runner\Release` to `publish\app`.
3. Runs Inno Setup with `installer\FinanceApp.iss`, producing
   `publish\FinancialWorkspace-1.0.0-setup.exe`.

Useful switches: `-SkipApi`, `-SkipClient`.

## What the installer does

- Installs the client under `{app}\app` and the API under `{app}\api`.
- Bundles the API next to the client. The client starts it on demand, bound to `http://127.0.0.1:5080`.
- Removes the legacy service and API startup task from previous installer versions.
- Creates Start Menu and Desktop shortcuts.
- Ships the Arabic font files that the client declares in `pubspec.yaml`.

If Windows blocks the user's standard Temp folder, launch the installer with
`powershell -ExecutionPolicy Bypass -File scripts\install-local.ps1`. The helper sets `TMP` and `TEMP`
to a writable `installer-temp` folder beside the setup executable before launching it.

## Running without the installer (developer)

```powershell
# API
powershell -ExecutionPolicy Bypass -File scripts\dev.ps1 -Task run-api   # http://localhost:5080

# client (needs the Flutter SDK)
cd client
flutter create --platforms=windows .   # first time only
flutter pub get
flutter gen-l10n
flutter run -d windows
```

On launch the desktop app checks `GET /health` and starts the bundled API when needed. The login page
shows a localized network error when the API cannot start or respond.

## Local API startup

The API is a normal console executable. The desktop client launches it as a detached child process,
which avoids requiring a Windows service wrapper or downloading the Windows Services hosting package
(**D15**). API logs are kept under the current user's Local AppData folder, outside the install folder.

## Database

For an installed **single PC** build the API uses **SQLite**: no server or internet connection is
needed. The database is `%ProgramData%\FinancialWorkspace\financeapp.db`, created on first start.
The developer run script stores its database under `%LOCALAPPDATA%\FinancialWorkspace`.
`scripts\backup.ps1 -Mode file` copies it; the retention rule keeps the last 14 copies.

For optional **office LAN** mode, switch `Database:Provider` to `SqlServer` and set
`ConnectionStrings:SqlServer`. The schema is then created from the code-first migrations instead of
`EnsureCreated` (D24).

`Database:Provider` also accepts `InMemory` (development and tests).

## Backups

```powershell
# SQL Server (default)
powershell -ExecutionPolicy Bypass -File scripts\backup.ps1

# schedule it daily
schtasks /Create /SC DAILY /TN "FinanceApp backup" /TR "powershell -ExecutionPolicy Bypass -File <repo>\scripts\backup.ps1" /ST 02:00
```

`scripts\backup.ps1 -Mode file` copies a file-based database instead. Retention defaults to the newest
14 backups.

## Release checklist

- [ ] `dotnet build -m:1` succeeds with 0 warnings
- [ ] `dotnet run --project tests/FinanceApp.TestRunner` — all tests green
- [ ] `scripts\publish.ps1` produces `publish\api`, `publish\app` and the setup executable
- [ ] Fresh install on a clean VM: client starts API, `/health` returns `ok`, login works in EN and AR
- [ ] Uninstall removes the legacy startup entries and leaves the database intact by default
