# Multi-Matter Pro — v1.0.0 (free stable release)

**Batch-format. Copy. SHA-256 verify. Safely eject.** Multi-Matter Pro is a free-to-use, source-available Windows x64 utility developed by Patrick Tiley. Use is permitted under the proprietary [free-use licence](FREE-USE-LICENCE.md); this is **not** an open-source licence.

## Download

Download the stable ZIP and its `SHA256SUMS.txt` from [Multi-Matter Pro v1.0.0](https://github.com/audiophyleproductions/Multi-Matter/releases/tag/pro-v1.0.0). The original Multi-Matter Free v1.0.1 remains independently available.

## Features

- Format-only, copy-only, verification-only and combined format → copy → SHA-256 verify workflows.
- Removable USB, SD and microSD support through compatible readers.
- Concurrent processing with per-device progress, error reporting and cancellation.
- Optional safe eject after successful stages.
- JSON/CSV job reports and DPI-aware WPF interface.

## Installation and verification

1. Download **both** `Multi-Matter-Pro-v1.0.0-win-x64.zip` and `SHA256SUMS.txt` from the official release.
2. Run this from the folder containing the ZIP:

   ```powershell
   Get-FileHash '.\Multi-Matter-Pro-v1.0.0-win-x64.zip' -Algorithm SHA256
   ```

3. Compare the hash against `SHA256SUMS.txt` from the **same release**. If they differ, do not run it. A matching hash confirms the downloaded archive matches the published archive, but does not alone prove the application is safe.
4. Extract the **entire** ZIP to a local folder; leave its DLLs beside `MultiMatterPro.exe`.
5. Scan the files with Windows Security or your existing antivirus. Run `MultiMatterPro.exe` and approve Windows UAC only if you want to run the storage-management application.

### Windows SmartScreen — unverified publisher

This release is not signed with a publicly trusted code-signing certificate. Windows may display **“Windows protected your PC”** or **“Unknown Publisher”** even for legitimate newly distributed applications. This warning is **neither proof of malware nor proof of safety**.

If Windows shows an *unrecognized app* warning, review the publisher and file details, verify the official GitHub download and SHA-256 checksum, and scan the application. Only if you trust the file and understand the risks may you choose **More info → Run anyway**, when Windows offers it. **Never bypass an explicit Trojan/malware warning, restore quarantined malicious files or disable Defender/SmartScreen.** Report a specific detection through [GitHub Issues](https://github.com/audiophyleproductions/Multi-Matter/issues).

### Storage safety

**Formatting permanently destroys data on selected volumes.** Back up important data, check the target drives carefully and approve only the operations you intended. Administrative privileges are required. Although the maintainer reports that local physical-device testing of all major RC4 workflows passed before this stable build, testing cannot guarantee compatibility with every storage device or Windows configuration.

## Build from source

Requires the .NET 10 SDK on Windows. From `pro`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Pro.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Pro-Stable-Release.ps1
```

The portable ZIP and checksum file are generated under `artifacts\github-release-stable`. MSIX files are **not** the official GitHub distribution format for this release.

## Ownership and licence

© 2026 Patrick Tiley. The unmodified executable is free for personal and internal business use under [FREE-USE-LICENCE.md](FREE-USE-LICENCE.md). Resale, redistribution and commercial reuse of source code or branding are restricted without written permission. Third-party software retains its own licence terms.

Report bugs and compatibility issues via [GitHub Issues](https://github.com/audiophyleproductions/Multi-Matter/issues).
