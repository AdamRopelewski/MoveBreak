$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$catalogPath = Join-Path $root 'src\MoveBreak\Data\exercises.json'
$assetDir = Join-Path $root 'src\MoveBreak\Assets\Exercises'
$magick = (Get-Command magick -ErrorAction SilentlyContinue).Source
if (-not $magick) { throw 'ImageMagick 7 (magick.exe) is required on PATH.' }
$items = Get-Content -LiteralPath $catalogPath -Raw | ConvertFrom-Json
$work = Join-Path ([System.IO.Path]::GetTempPath()) ('movebreak-media-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

try {
    foreach ($item in $items) {
        if ([string]::IsNullOrEmpty($item.mediaSourceUrl)) { continue }
        if ($item.key -notmatch '^[a-z0-9_]+$') { throw "Invalid key: $($item.key)" }
        if ($item.mediaFile -notmatch '^[a-z0-9_]+\.gif$') { throw "Invalid mediaFile for $($item.key)." }
        if ($item.mediaSourceUrl -notmatch '^https://raw\.githubusercontent\.com/bryllim/workout-guide/aac599224bb9780305239607ef98540b7e0ce389/packages/workout-guide/assets/[a-z0-9-]+/frame-1\.svg$') {
            throw "Expected pinned Workout Guide frame-1.svg URL for $($item.key)."
        }

        $frames = @()
        foreach ($number in 1..3) {
            $url = $item.mediaSourceUrl -replace 'frame-1\.svg$', "frame-$number.svg"
            $file = Join-Path $work "$($item.key)-$number.svg"
            $response = Invoke-WebRequest -Uri $url -OutFile $file -PassThru
            if ([int]$response.StatusCode -ne 200 -or (Get-Item -LiteralPath $file).Length -eq 0) {
                throw "Download failed: $url"
            }
            $contentType = [string]$response.Headers['Content-Type']
            if ($contentType -notmatch 'svg\+xml|text/plain|application/octet-stream') {
                throw "Unexpected MIME '$contentType': $url"
            }
            if ((Get-Content -LiteralPath $file -Raw) -notmatch '<svg\b') { throw "Invalid SVG: $url" }
            $frames += $file
        }

        $output = Join-Path $work $item.mediaFile
        & $magick -background none -dispose Background -delay 45 $frames[0] $frames[1] $frames[2] $frames[1] -loop 0 $output
        if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $output)) { throw "GIF conversion failed: $($item.key)" }
        $count = @(& $magick identify $output).Count
        $framesInfo = @(& $magick identify -format '%wx%h %D\n' $output)
        if ($LASTEXITCODE -ne 0 -or $count -ne 4 -or (Get-Item -LiteralPath $output).Length -eq 0 -or
            @($framesInfo | Where-Object { $_ -ne '512x512 Background' }).Count -gt 0) {
            throw "Invalid GIF animation: $($item.key)"
        }
        $hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($item.mediaSha256 -and $hash -ne $item.mediaSha256.ToLowerInvariant()) {
            throw "SHA-256 mismatch for $($item.key): $hash"
        }
        Write-Host "$($item.mediaFile) $hash"
    }
    New-Item -ItemType Directory -Force -Path $assetDir | Out-Null
    foreach ($item in $items) {
        if ([string]::IsNullOrEmpty($item.mediaSourceUrl)) { continue }
        Copy-Item -LiteralPath (Join-Path $work $item.mediaFile) -Destination (Join-Path $assetDir $item.mediaFile) -Force
    }
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
