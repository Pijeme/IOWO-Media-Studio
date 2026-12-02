@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\Setup-Prototype.ps1"
if errorlevel 1 (
  echo Setup did not finish. See the message above and .state\install.log.
) else (
  echo Setup finished. Double-click Launch.cmd to open Studio.
)
pause
