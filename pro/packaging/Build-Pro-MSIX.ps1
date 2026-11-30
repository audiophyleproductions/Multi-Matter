# Multi-Matter Pro 1.0.0 RC4 — Windows Store unsigned MSIX candidate builder.
# Uses only reserved Pro identity, never Free identity. Does not sign, install, or submit.
[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+\.0$')]
    [string] $PackageVersion = '1.0.0.0'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$identityFile = Join-Path $PSScriptRoot 'StoreIdentity.json'
$manifestTemplatePath = Join-Path $PSScriptRoot 'Package.appxmanifest.Store.xml'
$metadata = Get-Content -LiteralPath $identityFile -Raw -Encoding UTF8 | ConvertFrom-Json
if ($metadata.IdentityName -cne 'PatrickTiley.Multi-MatterPro' -or
    $metadata.Publisher -cne 'CN=FF1B8465-DEDC-4581-9F9C-306E885817EE' -or
    $metadata.PublisherDisplayName -cne 'Patrick Tiley' -or
    $metadata.StoreId -cne '9NW99RJZW0RQ') {
    throw 'StoreIdentity.json does not match the reserved Multi-Matter Pro Partner Center identity.'
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 10 SDK is required.'
}
$artifacts = Join-Path $root 'artifacts'
$payload = Join-Path $artifacts 'pro-msix-staging'
$output = Join-Path $artifacts ("MultiMatterPro_{0}_x64_UNSIGNED.msix" -f $PackageVersion)
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
if (Test-Path $payload) { Remove-Item -LiteralPath $payload -Recurse -Force }
if (Test-Path $output) { Remove-Item -LiteralPath $output -Force }
New-Item -ItemType Directory -Path $payload -Force | Out-Null

Write-Host 'Publishing Multi-Matter Pro (self-contained Windows x64)...' -ForegroundColor Cyan
& dotnet publish (Join-Path $root 'src\MultiMatter.Pro.App\MultiMatter.Pro.App.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -p:PublishTrimmed=false -o $payload
if ($LASTEXITCODE -ne 0) { throw 'Pro app publish failed; no MSIX was produced.' }
if (-not (Test-Path (Join-Path $payload 'MultiMatterPro.exe'))) {
    throw 'Pro executable missing from publish output.'
}
$tiles = Join-Path $payload 'Assets'
New-Item -ItemType Directory -Force -Path $tiles | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'Assets\*.png') -Destination $tiles -Force

# Populate actual Store manifest. Never derive Store identity from the Free repository.
[xml]$manifest = Get-Content -LiteralPath $manifestTemplatePath -Raw -Encoding UTF8
$packageIdentity = $manifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Identity"]')
$publisherDisplay = $manifest.SelectSingleNode('/*[local-name()="Package"]/*[local-name()="Properties"]/*[local-name()="PublisherDisplayName"]')
if ($null -eq $packageIdentity -or $null -eq $publisherDisplay) {
    throw 'Store manifest is missing required identity or publisher elements.'
}
if ($packageIdentity.GetAttribute('Name') -cne $metadata.IdentityName -or
    $packageIdentity.GetAttribute('Publisher') -cne $metadata.Publisher -or
    $publisherDisplay.InnerText -cne $metadata.PublisherDisplayName) {
    throw 'Store manifest identity does not match the Pro reservation.'
}
$packageIdentity.SetAttribute('Version', $PackageVersion)
if ($packageIdentity.GetAttribute('ProcessorArchitecture') -ne 'x64') {
    throw 'Store manifest must target x64.'
}
$manifestOut = Join-Path $payload 'AppxManifest.xml'
$manifest.Save($manifestOut)

# Windows SDK MakeAppx is not part of the .NET SDK.
$kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
if (-not (Test-Path $kits)) { throw 'Windows SDK not found: install MakeAppx.exe via the Windows 10/11 SDK.' }
$makeappx = @(Get-ChildItem -Path $kits -Recurse -Filter 'makeappx.exe' -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\makeappx\.exe$' } |
    Sort-Object FullName -Descending)
if ($makeappx.Count -eq 0) { throw 'Windows SDK x64 MakeAppx.exe is missing.' }
Write-Host ("Packaging reserved Pro Store identity: {0}" -f $metadata.IdentityName) -ForegroundColor Cyan
& $makeappx[0].FullName pack /o /d $payload /p $output
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $output)) {
    throw 'MakeAppx failed. Check manifest errors and the Windows SDK installation.'
}
$hash = Get-FileHash -LiteralPath $output -Algorithm SHA256
Write-Host ("Unsigned MSIX candidate: {0}" -f $output) -ForegroundColor Green
Write-Host ("SHA-256: {0}" -f $hash.Hash)
Write-Warning 'This MSIX is unsigned and NOT yet Microsoft Store certified.'
Write-Warning 'The current executable requests Administrator rights even for copy-only jobs.'
Write-Warning 'Restricted allowElevation approval and real packaged-drive testing are mandatory before submission.'
