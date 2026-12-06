@echo off
rem Starts the newest FinancialWorkspace setup in this folder with its temporary files in a folder next
rem to it, for PCs where Windows or a security program blocks the normal Temp folder
rem ("Setup was unable to create the directory ...\AppData\Local\Temp\is-....tmp. Error 5").
setlocal
set "HERE=%~dp0"
set "TMP=%HERE%installer-temp"
set "TEMP=%HERE%installer-temp"
if not exist "%TMP%" mkdir "%TMP%"
set "SETUP="
for /f "delims=" %%F in ('dir /b /o:n "%HERE%FinancialWorkspace-*-setup.exe" 2^>nul') do set "SETUP=%%F"
if "%SETUP%"=="" (
  echo The setup file FinancialWorkspace-*-setup.exe was not found next to this file.
  pause
  exit /b 1
)
echo Installing %SETUP% ...
start "" /wait "%HERE%%SETUP%"
endlocal
