# Multi-Matter Pro v1.0.0 stable portable GitHub release builder.
# Run from a dedicated stable branch. No drive formatting, installation, or GitHub publishing.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($root)) { throw 'Save this script in the pro folder before running.' }
$project = Join-Path $root 'src\MultiMatter.Pro.App\MultiMatter.Pro.App.csproj'
$testScript = Join-Path $root 'Test-Pro.ps1'
$license = Join-Path $root 'FREE-USE-LICENCE.md'
$readme = Join-Path $root 'README.md'
if (-not (Test-Path $project)) { throw "Project missing: $project" }
if (-not (Test-Path $testScript)) { throw "Test script missing: $testScript" }
if (-not (Test-Path $license)) { throw "Licence missing: $license" }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '.NET 10 SDK is required.' }
[xml]$csproj = Get-Content -LiteralPath $project -Raw
$version = [string]$csproj.Project.PropertyGroup.Version
if ($version -cne '1.0.0') { throw "Project version is '$version'; expected stable '1.0.0'. Do not publish." }
Write-Host 'Running 27 simulated-media regression checks...' -ForegroundColor Cyan
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $testScript
if ($LASTEXITCODE -ne 0) { throw 'Regression tests failed. Stable build stopped.' }
$releaseDir = Join-Path $root 'artifacts\github-release-stable'
$payload = Join-Path $releaseDir 'Multi-Matter-Pro-v1.0.0-win-x64'
$zip = Join-Path $releaseDir 'Multi-Matter-Pro-v1.0.0-win-x64.zip'
$checksums = Join-Path $releaseDir 'SHA256SUMS.txt'
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null
if (Test-Path $payload) { Remove-Item -LiteralPath $payload -Recurse -Force }
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force }
New-Item -ItemType Directory -Path $payload -Force | Out-Null
Write-Host 'Publishing self-contained Windows x64 build...' -ForegroundColor Cyan
& dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -o $payload
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
$exe = Join-Path $payload 'MultiMatterPro.exe'
if (-not (Test-Path $exe)) { throw 'EXE missing after publish.' }
Get-ChildItem -LiteralPath $payload -Filter '*.pdb' -File -Recurse | Remove-Item -Force
Copy-Item -LiteralPath $license -Destination (Join-Path $payload 'FREE-USE-LICENCE.md')
Copy-Item -LiteralPath $readme -Destination (Join-Path $payload 'README.md')
$notice = @'
MULTI-MATTER PRO v1.0.0 — FREE WINDOWS x64 RELEASE

1. Download ZIP and SHA256SUMS.txt from the official GitHub release.
2. Verify the ZIP SHA-256 hash against SHA256SUMS.txt.
3. Extract the ENTIRE ZIP. Keep all supporting runtime files beside MultiMatterPro.exe.
4. Scan the extracted files with Microsoft Defender or your antivirus.
5. Run MultiMatterPro.exe; normal Windows administrator (UAC) approval is required.
6. This executable is not signed with a publicly trusted code-signing certificate.
   SmartScreen may display an unrecognized-app warning. Only consider proceeding
   after verifying the official source, checksum and security scan. Never bypass
   an explicit malware or Trojan detection or disable Windows security controls.

Formatting permanently erases data from selected volumes. Always back up data,
verify targets and explicitly confirm operations. This release has not been
certified by the Microsoft Store. Read README.md and FREE-USE-LICENCE.md.
'@
Set-Content -LiteralPath (Join-Path $payload 'READ-ME-FIRST.txt') -Value $notice -Encoding UTF8
Compress-Archive -LiteralPath $payload -DestinationPath $zip -CompressionLevel Optimal -Force
$sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
Set-Content -LiteralPath $checksums -Value ("{0}  {1}" -f $sha, [IO.Path]::GetFileName($zip)) -Encoding ASCII
Write-Host "PASS: Stable ZIP: $zip" -ForegroundColor Green
Write-Host "PASS: Checksum file: $checksums" -ForegroundColor Green
Write-Host "SHA-256: $sha" -ForegroundColor Green
Write-Warning 'Publication must be done manually after inspecting packaged files and verifying the real-world acceptance-test sign-off.'
