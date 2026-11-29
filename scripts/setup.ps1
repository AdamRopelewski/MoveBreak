$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$installDir = Join-Path $env:LOCALAPPDATA "Programs\MoveBreak"
$publishDir = Join-Path $root "out\publish"

function Has-DotNet10Sdk {
    try {
        $sdks = & dotnet --list-sdks 2>$null
        if ($LASTEXITCODE -ne 0) { return $false }
        return [bool]($sdks | Select-String '^\s*10\.0\.')
    } catch {
        return $false
    }
}

function Invoke-Native([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command failed with exit code $LASTEXITCODE."
    }
}

Write-Host ""
Write-Host "MoveBreak setup" -ForegroundColor Green
Write-Host "===============" -ForegroundColor DarkGray

if (-not (Has-DotNet10Sdk)) {
    Write-Host ".NET 10 SDK not found. Installing it with WinGet..." -ForegroundColor Yellow
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        throw "WinGet is unavailable. Install the .NET 10 SDK, then run setup.bat again."
    }

    Invoke-Native "winget" @(
        "install", "--id", "Microsoft.DotNet.SDK.10", "--source", "winget",
        "--accept-source-agreements", "--accept-package-agreements"
    )

    $env:PATH = [Environment]::GetEnvironmentVariable("PATH","Machine") + ";" +
                [Environment]::GetEnvironmentVariable("PATH","User")
    if (-not (Has-DotNet10Sdk)) {
        throw ".NET 10 SDK was installed but is not visible in this shell yet. Close this window and run setup.bat again."
    }
}

Write-Host "Using installed .NET 10 SDK:" -ForegroundColor DarkGray
& dotnet --list-sdks | Select-String '^\s*10\.0\.' | ForEach-Object { Write-Host "  $_" -ForegroundColor DarkGray }

& (Join-Path $PSScriptRoot "publish.ps1")

if (-not (Test-Path (Join-Path $publishDir "MoveBreak.exe"))) {
    throw "Publish completed without MoveBreak.exe."
}

Write-Host "Installing to $installDir ..." -ForegroundColor Cyan
$catalogPath = Join-Path $installDir "Data\exercises.json"
$catalogHashPath = Join-Path $installDir "Data\exercises.stock.sha256"
$catalogBackup = $null
if (Test-Path $installDir) {
    Get-Process MoveBreak -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 400
    if (Test-Path $catalogPath) {
        $installedHash = (Get-FileHash -LiteralPath $catalogPath -Algorithm SHA256).Hash
        $stockHash = if (Test-Path $catalogHashPath) { (Get-Content -LiteralPath $catalogHashPath -Raw).Trim() } else { "" }
        if ($installedHash -ne $stockHash) {
            $catalogBackup = [System.IO.File]::ReadAllBytes($catalogPath)
        }
    }
}
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
try {
    Copy-Item (Join-Path $publishDir "*") $installDir -Recurse -Force
    $publishedCatalog = Join-Path $publishDir "Data\exercises.json"
    (Get-FileHash -LiteralPath $publishedCatalog -Algorithm SHA256).Hash |
        Set-Content -LiteralPath $catalogHashPath -Encoding ASCII
} finally {
    if ($null -ne $catalogBackup) {
        [System.IO.File]::WriteAllBytes($catalogPath, $catalogBackup)
        Write-Host "Kept edited Data\exercises.json." -ForegroundColor Yellow
    }
}

# Start menu shortcut
$programs = [Environment]::GetFolderPath("Programs")
$shortcutPath = Join-Path $programs "MoveBreak.lnk"
$wsh = New-Object -ComObject WScript.Shell
$shortcut = $wsh.CreateShortcut($shortcutPath)
$shortcut.TargetPath = Join-Path $installDir "MoveBreak.exe"
$shortcut.WorkingDirectory = $installDir
$shortcut.IconLocation = (Join-Path $installDir "MoveBreak.exe") + ",0"
$shortcut.Save()

# Keep uninstaller beside the installed app.
Copy-Item (Join-Path $root "scripts\uninstall-installed.ps1") (Join-Path $installDir "uninstall.ps1") -Force
@'
@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1"
'@ | Set-Content (Join-Path $installDir "uninstall.bat") -Encoding ASCII

Write-Host ""
Write-Host "Installed. Starting MoveBreak..." -ForegroundColor Green
$startedAt = Get-Date
$appProcess = Start-Process (Join-Path $installDir "MoveBreak.exe") -WorkingDirectory $installDir -PassThru
Start-Sleep -Seconds 3
$appProcess.Refresh()
if ($appProcess.HasExited) {
    $logDir = Join-Path $env:LOCALAPPDATA "MoveBreak\logs"
    $recentLog = Get-ChildItem -LiteralPath $logDir -Filter "movebreak-*.log" -File -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $startedAt.AddSeconds(-1) } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($recentLog) {
        Write-Host "Recent error log: $($recentLog.FullName)" -ForegroundColor Yellow
        Get-Content -LiteralPath $recentLog.FullName -Tail 40
    }
    throw "MoveBreak exited after launch (exit code $($appProcess.ExitCode)). Logs: $logDir"
}
