@echo off
setlocal
cd /d "%~dp0"
dotnet run --project src\MoveBreak\MoveBreak.csproj
if errorlevel 1 pause
