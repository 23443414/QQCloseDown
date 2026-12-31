@echo off
cd /d "%~dp0"
wscript //nologo "%~dp0scripts\start-assistant.vbs"
if errorlevel 1 (
  echo Silent launch failed, trying visible mode...
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\start-portable.ps1"
  if errorlevel 1 pause
)
