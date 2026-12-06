@echo off
REM Double-click this file. It installs the C++ build tools (for the Flutter Windows client)
REM and Inno Setup (for the setup .exe). It asks for administrator rights once.
REM Do NOT run this from a terminal opened inside the app: those are sandboxed.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install-toolchain.ps1"
