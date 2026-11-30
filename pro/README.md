# Multi-Matter Pro V1.0.0 RC4 — DPI diagnostic release candidate

This package makes **one deliberate application change** from RC3: `app.manifest` declares both `PerMonitorV2` (modern Windows) and the legacy `true/pm` DPI fallback. The storage engine, copy/verify/eject handling, UI/branding and reserved Pro MSIX identity are unchanged.

RC3 has already passed 27 automated regression tests and the six user acceptance checks. The Windows App Certification Kit reported **PASSED WITH WARNINGS**, including a DPI-awareness warning. The existing RC3 manifest *already* declared `PerMonitorV2`; the warning alone does **not** prove the running process is DPI-unaware. RC4 therefore provides `Test-Dpi-Awareness.ps1` to inspect the **actual embedded executable manifest** and query the **running process**.

## Windows steps

From an elevated PowerShell in this extracted folder:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Pro.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\packaging\Build-Pro-MSIX.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Dpi-Awareness.ps1
```

At this stage the script should show **both** `PerMonitorV2` and `true/pm` in the **embedded executable**. The runtime DPI check is optional until Pro is running.

Only if build and diagnostics pass, locally sign the *test copy*:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\packaging\Sign-Local-Test-MSIX.ps1
```

Close Pro, then replace the existing Pro test installation with the signed RC4 package. **This leaves Free untouched**, but uninstalls the previous Pro build (same package version):

```powershell
Get-AppxPackage -Name 'PatrickTiley.Multi-MatterPro' | Remove-AppxPackage
Add-AppxPackage -Path '.\artifacts\MultiMatterPro_1.0.0.0_x64_TEST_SIGNED.msix'
```

Launch Pro from Start, rerun `Test-Dpi-Awareness.ps1`, and verify that the process reports `Per-monitor aware`. Then run WACK against `PatrickTiley.Multi-MatterPro`. If the WACK DPI warning persists *despite* the embedded manifest and runtime results, record it as a tooling discrepancy rather than downgrading the app to system awareness solely to remove a warning.

## WACK blocked-executables finding

The reported **optional** Windows-S-mode blocked-executables test flagged API imports inside packaged runtime/WPF libraries (`WindowsBase.dll`, etc.). This does not establish that Pro itself executes arbitrary external programs, nor does it guarantee Microsoft Store approval. Test/review the app's actual subprocess usage and document Windows S-mode support accurately; do not delete framework assemblies at random.

## Release blockers independent of DPI

- Restricted `allowElevation` capability has **not** been approved by Microsoft merely because WACK passes.
- RC4's new embedded manifest and packaged-app operation must be validated on Windows.
- Public production MSIX should not contain unnecessary PDBs; review trimming/debug symbol packaging separately.
- Maintain private Pro-only source, packaging and app identity; do not publish code to Free.
