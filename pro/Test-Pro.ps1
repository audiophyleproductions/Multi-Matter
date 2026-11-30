# Local, non-destructive developer validation. NEVER formats physical drives.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Write-Host 'Multi-Matter Pro - 1.0.0 RC4 local validation (simulated drives only)' -ForegroundColor Cyan
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 10 SDK is not installed. Install it before testing.'
}
dotnet --version
if ($LASTEXITCODE -ne 0) { throw 'Could not run dotnet SDK.' }
dotnet restore .\MultiMatterPro.slnx
if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
dotnet build .\MultiMatterPro.slnx -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
dotnet run --project .\src\MultiMatter.Pro.Core.Tests\MultiMatter.Pro.Core.Tests.csproj -c Release --no-build --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Automated tests failed. Do not begin physical-drive testing.' }
Write-Host 'All non-destructive Pro regression checks passed.' -ForegroundColor Green
Write-Host 'Windows physical-drive tests remain mandatory before shipping.'
