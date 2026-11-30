# Multi-Matter Pro v1.0.0 RC4 -- portable GitHub prerelease builder
# Place in the pro/ folder. No signing, formatting, Git operations, or uploading.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($root)) { throw 'Script must be run from a saved .ps1 file.' }
$project = Join-Path $root 'src\MultiMatter.Pro.App\MultiMatter.Pro.App.csproj'
$tests = Join-Path $root 'Test-Pro.ps1'
$licence = Join-Path $root 'FREE-USE-LICENCE.md'
if (-not (Test-Path $project)) { throw "Missing Pro project: $project" }
if (-not (Test-Path $tests)) { throw "Missing Pro test runner: $tests" }
if (-not (Test-Path $licence)) { throw "Missing public-use licence: $licence" }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install .NET 10 SDK first.' }
Write-Host 'Running non-destructive simulated-drive regression tests...' -ForegroundColor Cyan
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tests
if ($LASTEXITCODE -ne 0) { throw 'Regression tests failed; refusing to build a distributable.' }
$releaseDir = Join-Path $root 'artifacts\github-release'
$payload = Join-Path $releaseDir 'Multi-Matter-Pro-v1.0.0-RC4-win-x64'
$zipPath = Join-Path $releaseDir 'Multi-Matter-Pro-v1.0.0-RC4-win-x64.zip'
$hashPath = Join-Path $releaseDir 'SHA256SUMS.txt'
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
if (Test-Path $payload) { Remove-Item -LiteralPath $payload -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
New-Item -ItemType Directory -Path $payload -Force | Out-Null
Write-Host 'Publishing portable self-contained Windows x64 application...' -ForegroundColor Cyan
& dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -o $payload
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
if (-not (Test-Path (Join-Path $payload 'MultiMatterPro.exe'))) { throw 'EXE missing from output.' }
# Leave all published runtime DLLs and dependencies in place; strip only development symbols.
Get-ChildItem -LiteralPath $payload -Recurse -File -Filter '*.pdb' | Remove-Item -Force
Copy-Item -LiteralPath $licence -Destination (Join-Path $payload 'FREE-USE-LICENCE.md')
$notice = @'
MULTI-MATTER PRO v1.0.0 RC4 - PUBLIC DEVELOPMENT PREVIEW

1. Extract the full ZIP to a normal writable folder.
2. Run MultiMatterPro.exe (Windows x64). Approve UAC if prompted.
3. Use only expendable/removable drives with no important data.
4. Do not run critical or unattended jobs; this is a prerelease.
5. The program is unsigned; Windows may show an Unknown Publisher or SmartScreen warning. Verify the SHA-256 checksum using the official GitHub release page before running it. Do not install untrusted certificates or disable system protections.

Formatting permanently erases data. Copy/verification and safe-eject functions require real-device validation in your environment. This release is not approved by Microsoft Store.
See FREE-USE-LICENCE.md for permissions and restrictions.
'@
Set-Content -LiteralPath (Join-Path $payload 'READ-ME-FIRST.txt') -Value $notice -Encoding UTF8
Compress-Archive -LiteralPath $payload -DestinationPath $zipPath -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
Set-Content -LiteralPath $hashPath -Value ("{0}  {1}" -f $hash, [System.IO.Path]::GetFileName($zipPath)) -Encoding ASCII
Write-Host "RELEASE ZIP: $zipPath" -ForegroundColor Green
Write-Host "CHECKSUM FILE: $hashPath" -ForegroundColor Green
Write-Host "SHA256: $hash" -ForegroundColor Green
Write-Warning 'This is a PUBLIC PRERELEASE. Physical-drive safety/reliability tests must still be completed before a stable release.'
