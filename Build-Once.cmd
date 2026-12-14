@echo off
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -File "%~dp0scripts\Build-Launcher.ps1"
if errorlevel 1 (
  echo Builder stopped. Check the message above. No Windows security settings were changed.
  pause
  exit /b 1
)
exit /b 0
