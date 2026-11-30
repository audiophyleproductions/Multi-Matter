# Multi-Matter Pro — v1.0.0 RC4 (free development preview)

**Batch-format. Copy. SHA-256 verify. Safely eject.** Multi-Matter Pro is a free-to-use, source-available Windows x64 utility by Patrick Tiley, with proprietary redistribution restrictions.

## Download

Get the **Pro RC4** prerelease from the [official GitHub release](https://github.com/audiophyleproductions/Multi-Matter/releases/tag/pro-v1.0.0-rc4). Download `Multi-Matter-Pro-v1.0.0-RC4-win-x64.zip` and `SHA256SUMS.txt`.

Multi-Matter Free V1.0.1 remains available separately.

## Install and verify the download

1. Download the ZIP from the official GitHub release linked above. Do not download repackaged copies from other sites.
2. Open PowerShell in the folder containing the ZIP and run:

   ```powershell
   Get-FileHash '.\Multi-Matter-Pro-v1.0.0-RC4-win-x64.zip' -Algorithm SHA256
   ```

3. Compare the full hash with `SHA256SUMS.txt` from the **same release**. For the original published RC4 asset, the expected ZIP hash is:

   `ED749629C5924FD6F01DB26BF80F51637F85AD81A504B9A45ECD90E4F8F8AEE5`

   If the hash does not match, do **not** run the program; download it again from the official release and report the discrepancy.
4. Extract the **entire** ZIP to a folder. Keep the supporting files alongside `MultiMatterPro.exe`.
5. Scan the extracted files with Windows Security or your preferred antivirus. Run `MultiMatterPro.exe` and approve the normal Windows User Account Control (UAC) request only if you intend to use its storage-management functions.

### Windows SmartScreen / unverified publisher notice

Multi-Matter Pro RC4 is **not digitally signed with a publicly trusted code-signing certificate**. Windows may show a blue **“Windows protected your PC”** Microsoft Defender SmartScreen / unrecognized-app warning or identify the **publisher as unknown**. This can happen with a legitimate, newly distributed unsigned application and is **not, by itself, proof of malware or proof of safety**.

If you encounter the standard *unrecognized app* warning, first confirm the download came from this repository, its SHA-256 hash matches the published checksum, and the antivirus scan reports no threat. If you understand the risk and trust the file, you may select **More info** and then **Run anyway** if Windows offers that option. Do not disable SmartScreen, Microsoft Defender, or other security protections.

**If Windows Security identifies an actual threat** (such as a Trojan, malware detection, quarantine or blocked malicious file), **do not override or restore it**. Stop and [report the exact detection](https://github.com/audiophyleproductions/Multi-Matter/issues), including the detection name and file hash. Hash verification proves file integrity relative to this release; it does not prove the software is safe.

> **Administrator and data warning:** Multi-Matter Pro requests administrator privileges. Formatting permanently erases data on selected storage volumes. RC4 is a development preview: use only expendable media with backed-up contents.

## Features in RC4

- Independent or combined format, copy and SHA-256 verification stages.
- User-selected target drives; support for removable USB and SD/microSD media through compatible readers.
- Multiple-drive processing with per-drive progress, cancellation and errors.
- Optional safe eject after successful job stages.
- JSON and CSV operation reports.
- Per-monitor-V2 DPI support in the app manifest.

## Important prerelease limitations

RC4 passed 27 simulated-drive regression tests in the documented development workflow; **complete physical-drive acceptance tests are still required** before a stable release. Use only expendable removable storage with backed-up data. Formatting permanently erases selected volumes.

The portable executable requires Windows x64. It is not Microsoft Store certified. This release is provided for development evaluation, not production-critical formatting jobs.

## Building from source

Requires the .NET 10 SDK on Windows. In the `pro` folder:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Pro.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Pro-GitHub-Release.ps1
```

The portable ZIP and `SHA256SUMS.txt` are generated in `artifacts\github-release`. The MSIX packaging scripts remain for local development and Store experimentation; they are not the public distribution channel for this prerelease.

## Ownership and licence

Copyright © 2026 Patrick Tiley. Free personal and internal business use of the unmodified application is permitted by [FREE-USE-LICENCE.md](FREE-USE-LICENCE.md). Public source visibility does **not** permit resale, redistribution, sublicensing or commercial reuse of code or branding without written permission. See the licence for details.

Report issues through the [repository's GitHub Issues page](https://github.com/audiophyleproductions/Multi-Matter/issues).
