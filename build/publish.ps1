# Builds the portable release: two self-contained single-file exes for Windows x64
# (no .NET installation needed on the target PC) plus README and LICENSE in one zip.
# Usage: pwsh build/publish.ps1 [-Version 0.1.0]
param([string]$Version = '0.1.0')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'artifacts'
$stage = Join-Path $out "OneDriveFolderRestore-$Version-win-x64"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force $stage | Out-Null

foreach ($project in 'OneDriveFolderRestore.App', 'OneDriveFolderRestore.Cli') {
    dotnet publish (Join-Path $root "src/$project") -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:Version=$Version -o $stage
    if ($LASTEXITCODE -ne 0) { throw "publish failed: $project" }
}

Copy-Item (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') $stage
$zip = "$stage.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Get-ChildItem $stage | Select-Object Name, Length | Format-Table -AutoSize
$sha = [Security.Cryptography.SHA256]::Create()
$stream = [IO.File]::OpenRead($zip)
try { $hash = ([BitConverter]::ToString($sha.ComputeHash($stream)) -replace '-', '') } finally { $stream.Dispose(); $sha.Dispose() }
"$hash  $(Split-Path -Leaf $zip)" | Set-Content "$zip.sha256" -Encoding ascii
Write-Host "Created $zip"
Write-Host "SHA-256 $hash"
