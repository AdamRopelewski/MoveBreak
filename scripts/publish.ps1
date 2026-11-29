param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "out\publish"
$stage = Join-Path $root ("out\publish-stage-" + [guid]::NewGuid().ToString('N'))
$project = Join-Path $root "src\MoveBreak\MoveBreak.csproj"
$catalog = Join-Path $root "src\MoveBreak\Data\exercises.json"
$assets = Join-Path $root "src\MoveBreak\Assets\Exercises"

$normalizedVersion = $Version.Trim()
if ($normalizedVersion.StartsWith("v", [System.StringComparison]::OrdinalIgnoreCase)) {
    $normalizedVersion = $normalizedVersion.Substring(1)
}
if ($normalizedVersion -and $normalizedVersion -notmatch '^\d+\.\d+\.\d+([.-][0-9A-Za-z.-]+)?$') {
    throw "Invalid Version '$Version'. Expected semantic version like 0.2.0 or v0.2.0."
}

function Invoke-DotNet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

foreach ($item in (Get-Content -LiteralPath $catalog -Raw | ConvertFrom-Json)) {
    if ([string]::IsNullOrEmpty($item.mediaFile)) { continue }
    if ($item.mediaFile -notmatch '^[a-z0-9_]+\.gif$') { throw "Invalid mediaFile for $($item.key)." }
    $file = Join-Path $assets $item.mediaFile
    if (!(Test-Path -LiteralPath $file) -or (Get-Item -LiteralPath $file).Length -eq 0) { throw "Missing GIF: $file" }
    if ($item.mediaSha256 -and (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $item.mediaSha256) {
        throw "SHA-256 mismatch: $file"
    }
}
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Write-Host "Restoring MoveBreak for win-x64..." -ForegroundColor Cyan
Invoke-DotNet @("restore", $project, "-r", "win-x64")

Write-Host "Publishing MoveBreak (.NET 10, win-x64, self-contained)..." -ForegroundColor Cyan
$publishArgs = @(
    "publish", $project,
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "--no-restore",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:DebugType=None",
    "-p:DebugSymbols=false",
    "-o", $stage
)
if ($normalizedVersion) {
    $publishArgs += "-p:Version=$normalizedVersion"
}
Invoke-DotNet $publishArgs

if (-not (Test-Path (Join-Path $stage "MoveBreak.exe"))) {
    throw "Publish did not produce MoveBreak.exe."
}

foreach ($item in (Get-Content -LiteralPath $catalog -Raw | ConvertFrom-Json)) {
    if ([string]::IsNullOrEmpty($item.mediaFile)) { continue }
    $published = Join-Path $stage "Assets\Exercises\$($item.mediaFile)"
    if (!(Test-Path -LiteralPath $published)) { throw "Published GIF missing: $published" }
    if ($item.mediaSha256 -and (Get-FileHash -LiteralPath $published -Algorithm SHA256).Hash -ne $item.mediaSha256) {
        throw "Published GIF SHA-256 mismatch: $published"
    }
}

if (Test-Path $out) {
    $backup = Join-Path $root ("out\publish-backup-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    if (Test-Path $backup) { throw "Backup path already exists: $backup" }
    Move-Item -LiteralPath $out -Destination $backup
    Write-Host "Previous publish preserved at: $backup" -ForegroundColor Yellow
}
Move-Item -LiteralPath $stage -Destination $out

Write-Host "Published to: $out" -ForegroundColor Green
