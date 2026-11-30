# Multi-Matter Pro RC4 — read-only DPI inspection.
# Requires Windows SDK mt.exe for the executable's embedded manifest.
# Optionally reports the running Pro process's actual DPI awareness.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $PSScriptRoot).Path
$exeCandidates = @(
  (Join-Path $root 'artifacts\pro-msix-staging\MultiMatterPro.exe'),
  (Join-Path $root 'src\MultiMatter.Pro.App\bin\Release\net10.0-windows\win-x64\MultiMatterPro.exe')
)
$exe = $exeCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $exe) { throw 'Compiled MultiMatterPro.exe missing. Run Test-Pro.ps1 or Build-Pro-MSIX.ps1 first.' }
$kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$mt = @(Get-ChildItem -LiteralPath $kits -Recurse -Filter 'mt.exe' -ErrorAction SilentlyContinue |
  Where-Object { $_.FullName -match '\\x64\\mt\.exe$' } |
  Sort-Object FullName -Descending | Select-Object -First 1)
if ($mt.Count -eq 0) { throw 'Windows SDK x64 mt.exe missing; install the SDK tools.' }
$tmp = Join-Path $env:TEMP ('MMPro-embedded-manifest-' + [guid]::NewGuid().ToString('N') + '.xml')
try {
  & $mt[0].FullName -nologo ("-inputresource:{0};#1" -f $exe) ("-out:{0}" -f $tmp)
  if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $tmp)) {
    throw 'Could not read executable embedded manifest. Investigate ApplicationManifest build setting.'
  }
  [xml]$m = Get-Content -LiteralPath $tmp -Raw -Encoding UTF8
  $modern = @($m.SelectNodes('//*[local-name()="dpiAwareness"]'))
  $legacy = @($m.SelectNodes('//*[local-name()="dpiAware"]'))
  $runlevel = @($m.SelectNodes('//*[local-name()="requestedExecutionLevel"]'))
  Write-Host ('EXE: ' + $exe)
  Write-Host ('Embedded modern dpiAwareness: ' + $(if ($modern.Count) { $modern[0].InnerText } else { '(missing)' }))
  Write-Host ('Embedded legacy dpiAware: ' + $(if ($legacy.Count) { $legacy[0].InnerText } else { '(missing)' }))
  Write-Host ('Requested execution level: ' + $(if ($runlevel.Count) { $runlevel[0].GetAttribute('level') } else { '(missing)' }))
  if ($modern.Count -ne 1 -or $modern[0].InnerText.Trim() -ne 'PerMonitorV2') { throw 'PerMonitorV2 is missing from embedded EXE manifest.' }
  if ($legacy.Count -ne 1 -or $legacy[0].InnerText.Trim() -ne 'true/pm') { throw 'Legacy DPI fallback is missing from embedded EXE manifest.' }
  Write-Host 'PASS: Embedded DPI declarations are present.' -ForegroundColor Green
}
finally { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue }

$pro = @(Get-Process -Name 'MultiMatterPro' -ErrorAction SilentlyContinue)
if ($pro.Count -eq 0) {
  Write-Host 'Runtime DPI check skipped: launch installed Multi-Matter Pro and rerun this script.' -ForegroundColor Yellow
  return
}
# Windows shcore GetProcessDpiAwareness: 0=unaware, 1=system aware, 2=per-monitor aware.
# API does not distinguish per-monitor v1 from v2; manifest inspection above covers v2 intent.
if (-not ('MMProDpiNative' -as [type])) {
  Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MMProDpiNative {
    [DllImport("shcore.dll", ExactSpelling = true)]
    public static extern int GetProcessDpiAwareness(IntPtr processHandle, out int awareness);
}
'@
}
foreach ($p in $pro) {
  $awareness = -1
  $hr = [MMProDpiNative]::GetProcessDpiAwareness($p.Handle, [ref]$awareness)
  $mode = switch ($awareness) { 0 {'Unaware'} 1 {'System aware'} 2 {'Per-monitor aware'} default {'Unknown'} }
  Write-Host ("Process PID {0}: DPI={1} ({2}), HRESULT={3}" -f $p.Id, $awareness, $mode, $hr)
  if ($hr -ne 0 -or $awareness -ne 2) {
    Write-Warning 'Running process is not confirmed per-monitor DPI-aware; investigate before Store submission.'
  } else {
    Write-Host 'PASS: Running process reports per-monitor DPI awareness.' -ForegroundColor Green
  }
}
