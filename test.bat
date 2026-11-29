@echo off
setlocal
cd /d "%~dp0"
dotnet test MoveBreak.sln -c Release
if errorlevel 1 pause
