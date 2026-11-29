@echo off
setlocal
cd /d "%~dp0"
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts\build-msix.ps1 %*
if errorlevel 1 pause
