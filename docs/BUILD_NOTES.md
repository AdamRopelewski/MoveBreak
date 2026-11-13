# Build notes

## Verification on 2026-11-13

- `dotnet build MoveBreak.sln -c Release`: exit 0, zero warnings and errors.
- `dotnet run --project tests/MoveBreak.SmokeTests/MoveBreak.SmokeTests.csproj -c Release`: exit 0; 36 exercises and 36 animated GIFs passed catalog and source checks.
- The smoke program runs history, recent history, scheduler, pattern statistics, flow and catalog checks. Flow checks create a form without showing it; they do not verify UI rendering.
- Scheduler tests compare nonzero history weights with zero; they do not distinguish weighted sums from counts. Key-weight and last-completion tie-breaks lack isolated tests. History tests lack a mixed snapshot/fallback case for the two metadata fields.
- The implementation log records an earlier successful local publish with 36 exercises and 32 GIFs. Four GIFs were supplied afterward. This verification did not run a new publish or installation.

On Windows, `test.bat` runs the smoke suite. `setup.bat` installs the .NET 9 SDK through WinGet when needed, publishes a self-contained `win-x64` build and installs MoveBreak per user.

## .NET 9 WinForms analyzer

Custom-control runtime properties use `DesignerSerializationVisibility.Hidden`. The WFO1000 analyzer is not suppressed.
