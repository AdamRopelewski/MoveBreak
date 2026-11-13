@echo off
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\setup.ps1"
if errorlevel 1 (
  echo.
  echo Instalacja nie powiodla sie. Zostaw to okno otwarte i sprawdz komunikat wyzej.
  pause
)
