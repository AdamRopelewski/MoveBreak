param(
    [string]$Version = "0.3.1"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$cleanVer = $Version.Trim() -replace '^[vV]', ''
if ($cleanVer -notmatch '^(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?$') {
    throw "Invalid MSIX version '$Version'. Expected MAJOR.MINOR.PATCH (e.g. 0.3.0)."
}
$msixVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3]).$(if ($Matches[4]) { $Matches[4] } else { '0' })"

$makeAppx = (Get-Command makeappx.exe -ErrorAction SilentlyContinue)?.Source
if (-not $makeAppx) {
    $sdkRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    if (Test-Path $sdkRoot) {
        $makeAppx = Get-ChildItem -LiteralPath $sdkRoot -Filter "makeappx.exe" -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -like '*\x64\makeappx.exe' } |
            Sort-Object FullName -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
}
if (-not $makeAppx) {
    throw "makeappx.exe not found. Install the Windows 10/11 SDK."
}

& (Join-Path $PSScriptRoot "publish.ps1") -Version "$($Matches[1]).$($Matches[2]).$($Matches[3])"

$stage = Join-Path $root ("out\msix-stage-" + [guid]::NewGuid().ToString('N'))
$outDir = Join-Path $root "out\msix"
New-Item -ItemType Directory -Force -Path $stage, $outDir | Out-Null

try {
    Copy-Item -Path (Join-Path $root "out\publish\*") -Destination $stage -Recurse -Force
    Copy-Item -Path (Join-Path $root "packaging\msix\Assets\*") -Destination (Join-Path $stage "Assets") -Force

    $manifest = Get-Content -LiteralPath (Join-Path $root "packaging\msix\AppxManifest.xml") -Raw -Encoding utf8
    $manifest = $manifest.Replace("__VERSION__", $msixVersion)
    Set-Content -LiteralPath (Join-Path $stage "AppxManifest.xml") -Value $manifest -Encoding utf8

    $msixPath = Join-Path $outDir "MoveBreak-$msixVersion-x64.msix"
    if (Test-Path -LiteralPath $msixPath) { Remove-Item -LiteralPath $msixPath -Force }

    & $makeAppx pack /d $stage /p $msixPath /o
    if ($LASTEXITCODE -ne 0) { throw "makeappx failed with exit code $LASTEXITCODE." }

    Write-Host "MSIX created: $msixPath" -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}
