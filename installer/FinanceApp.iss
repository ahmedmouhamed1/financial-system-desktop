; Inno Setup script for the Financial Workspace desktop app (Section 17).
;
; Build with: iscc /DSourceRoot=<repo> /DOutputRoot=<repo>\publish installer\FinanceApp.iss
;
; What it installs:
;   * the Flutter Windows client under {app}\app
;   * the self-contained ASP.NET Core API under {app}\api
;   * the API bundled under {app}\api; the desktop client starts it on a free loopback port, and the API
;     stops by itself when the client closes (everything is local: no internet is needed)
;   * Start Menu and Desktop shortcuts
;   * the Arabic font files shipped by the client (when present)
;
; Mode A (single PC, Section 17) is assumed. For Mode B (office LAN) install only the client and point
; Settings at the server URL.

#ifndef SourceRoot
  #define SourceRoot ".."
#endif
#ifndef OutputRoot
  #define OutputRoot "..\publish"
#endif

#define AppName "Financial Workspace"
#define AppVersion "1.5.0"
#define ServiceName "FinanceAppApi"

[Setup]
AppId={{7F1B0A52-4C7E-4A63-9E2B-2D9C0E5B7A11}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Financial Workspace
DefaultDirName={autopf}\Financial Workspace
DefaultGroupName={#AppName}
OutputDir={#OutputRoot}
OutputBaseFilename=FinancialWorkspace-{#AppVersion}-setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
DisableProgramGroupPage=yes
; The Run value is written for the installing user on purpose (see [Registry]).
UsedUserAreasWarning=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startup"; Description: "Start {#AppName} automatically when Windows starts"; GroupDescription: "{cm:AdditionalIcons}"

[Registry]
; Start with Windows for the user who installs (the shop PC user). The app's Printing page can turn it
; off or on again; it writes the same value.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "FinancialWorkspace"; ValueData: """{app}\app\finance_workspace.exe"""; Flags: uninsdeletevalue; Tasks: startup

[Files]
Source: "{#OutputRoot}\app\*"; DestDir: "{app}\app"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "{#OutputRoot}\api\*"; DestDir: "{app}\api"; Flags: recursesubdirs createallsubdirs ignoreversion
; Daily backup helper (single-PC mode stores everything in one SQLite file).
Source: "{#SourceRoot}\scripts\backup.ps1"; DestDir: "{app}\tools"; Flags: ignoreversion

[Dirs]
; Database and backups live outside Program Files so they survive reinstalls and stay writable.
Name: "{commonappdata}\FinancialWorkspace"; Permissions: users-modify
Name: "{commonappdata}\FinancialWorkspace\backups"; Permissions: users-modify

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\app\finance_workspace.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\app\finance_workspace.exe"; Tasks: desktopicon

[Run]
; Daily 02:00 backup of the SQLite file, keeping the last 14 copies.
Filename: "{sys}\schtasks.exe"; Parameters: "/Create /SC DAILY /TN ""{#AppName} backup"" /TR ""powershell -ExecutionPolicy Bypass -File """"{app}\tools\backup.ps1"""" -Mode file -TargetDirectory """"{commonappdata}\FinancialWorkspace\backups"""""" /ST 02:00 /RL HIGHEST /F"; Flags: runhidden waituntilterminated
Filename: "{app}\app\finance_workspace.exe"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
function RunHidden(const FileName, Parameters: string): Integer;
var
  ResultCode: Integer;
begin
  Result := -1;
  if Exec(FileName, Parameters, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := ResultCode;
end;

// The desktop app starts the bundled API on demand. Remove startup mechanisms registered by
// earlier installer builds so they cannot contend for the same loopback port.
procedure CurStepChanged(CurStep: TSetupStep);
var
  SettingsPath: string;
  SettingsLines: TArrayOfString;
  DatabasePath: string;
  Index: Integer;
begin
  if CurStep = ssInstall then begin
    // Version 1.0 left its API running after the app closed; stop it so its files can be replaced.
    RunHidden(ExpandConstant('{sys}\taskkill.exe'), '/F /IM finance_workspace.exe');
    RunHidden(ExpandConstant('{sys}\taskkill.exe'), '/F /IM FinanceApp.Api.exe');
  end;
  if CurStep = ssPostInstall then begin
    // Keep the SQLite file in shared app data, outside Program Files.
    SettingsPath := ExpandConstant('{app}\api\appsettings.json');
    if LoadStringsFromFile(SettingsPath, SettingsLines) then begin
      DatabasePath := ExpandConstant('{commonappdata}\FinancialWorkspace\financeapp.db');
      StringChangeEx(DatabasePath, '\', '\\', True);
      for Index := 0 to GetArrayLength(SettingsLines) - 1 do
        if Pos('"Sqlite": "Data Source=financeapp.db"', SettingsLines[Index]) > 0 then
          SettingsLines[Index] := '    "Sqlite": "Data Source=' + DatabasePath + '",';
      SaveStringsToFile(SettingsPath, SettingsLines, False);
    end;
    // Remove legacy service/task registrations from previous installer versions.
    RunHidden(ExpandConstant('{sys}\sc.exe'), 'stop {#ServiceName}');
    RunHidden(ExpandConstant('{sys}\sc.exe'), 'delete {#ServiceName}');
    RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/End /TN "FinancialWorkspaceApi"');
    RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "FinancialWorkspaceApi" /F');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then begin
    RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/End /TN "FinancialWorkspaceApi"');
    RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "FinancialWorkspaceApi" /F');
    RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "{#AppName} backup" /F');
    RunHidden(ExpandConstant('{sys}\sc.exe'), 'stop {#ServiceName}');
    RunHidden(ExpandConstant('{sys}\sc.exe'), 'delete {#ServiceName}');
  end;
end;
