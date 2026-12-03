@echo off
cd /d "%~dp0"
if not exist "build\IOWOLiveStudio.exe" (
  echo Build the prototype first with scripts\Build.ps1.
  pause
  exit /b 1
)
start "IOWO Media Studio" "%~dp0build\IOWOLiveStudio.exe"
