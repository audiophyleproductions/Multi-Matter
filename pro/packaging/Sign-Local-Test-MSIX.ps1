# Sign an RC4 test COPY using an existing, local-only Pro test certificate.
# Run from an elevated PowerShell for consistency with prior testing.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifacts = Join-Path $root 'artifacts'
$source = Join-Path $artifacts 'MultiMatterPro_1.0.0.0_x64_UNSIGNED.msix'
$target = Join-Path $artifacts 'MultiMatterPro_1.0.0.0_x64_TEST_SIGNED.msix'
$publisher = 'CN=FF1B8465-DEDC-4581-9F9C-306E885817EE'
if (-not (Test-Path -LiteralPath $source)) { throw 'Unsigned RC4 package not found. Run Build-Pro-MSIX.ps1 first.' }
$cert = @(Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.Subject -ceq $publisher -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
    Sort-Object NotAfter -Descending | Select-Object -First 1)
if ($cert.Count -ne 1) { throw 'No matching Pro signing certificate with private key in CurrentUser/My; do not use the Free certificate.' }
$kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$tools = @(Get-ChildItem -Path $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
    Sort-Object FullName -Descending)
if ($tools.Count -eq 0) { throw 'Windows SDK x64 SignTool.exe missing.' }
Copy-Item -LiteralPath $source -Destination $target -Force
& $tools[0].FullName sign /fd SHA256 /s My /sha1 $cert[0].Thumbprint $target
if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
& $tools[0].FullName verify /pa /v $target
if ($LASTEXITCODE -ne 0) { throw 'Signature verification failed.' }
Write-Host "RC4 test-signed package: $target" -ForegroundColor Green
Write-Host "Certificate thumbprint: $($cert[0].Thumbprint)"
