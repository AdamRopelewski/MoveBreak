$ErrorActionPreference = "SilentlyContinue"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\MoveBreak"
Get-Process MoveBreak | Stop-Process -Force
Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "MoveBreak" -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath("Programs")) "MoveBreak.lnk") -Force -ErrorAction SilentlyContinue
Remove-Item $installDir -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "MoveBreak uninstalled. History was preserved in $env:LOCALAPPDATA\MoveBreak" -ForegroundColor Green
