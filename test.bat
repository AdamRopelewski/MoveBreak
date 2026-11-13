@echo off
setlocal
cd /d "%~dp0"
dotnet run --project tests\MoveBreak.SmokeTests\MoveBreak.SmokeTests.csproj -c Release
if errorlevel 1 pause
