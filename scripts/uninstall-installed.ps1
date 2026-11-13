$ErrorActionPreference = "SilentlyContinue"
$installDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Get-Process MoveBreak | Stop-Process -Force
Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "MoveBreak" -ErrorAction SilentlyContinue
$shortcut = Join-Path ([Environment]::GetFolderPath("Programs")) "MoveBreak.lnk"
Remove-Item $shortcut -Force -ErrorAction SilentlyContinue

# Data is intentionally preserved in %LOCALAPPDATA%\MoveBreak.
Start-Process powershell -ArgumentList "-NoProfile -WindowStyle Hidden -Command `"Start-Sleep 1; Remove-Item -LiteralPath '$installDir' -Recurse -Force`"" -WindowStyle Hidden
