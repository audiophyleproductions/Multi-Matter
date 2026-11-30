# Multi-Matter Pro — v1.0.0 RC4 (free development preview)

**Batch-format. Copy. SHA-256 verify. Safely eject.** Multi-Matter Pro is a free-to-use, source-available Windows x64 utility by Patrick Tiley, with proprietary redistribution restrictions.

## Download

Get the newest **Pro** prerelease from the [official GitHub Releases page](https://github.com/audiophyleproductions/Multi-Matter/releases). Choose the release tagged `pro-v1.0.0-rc4`, then download the portable Windows ZIP and `SHA256SUMS.txt`.

Multi-Matter Free V1.0.1 remains available separately.

## Features in RC4

- Independent or combined format, copy and SHA-256 verification stages.
- User-selected target drives; support for removable USB and SD/microSD media through compatible readers.
- Multiple-drive processing with per-drive progress, cancellation and errors.
- Optional safe eject after successful job stages.
- JSON and CSV operation reports.
- Per-monitor-V2 DPI support in the app manifest.

## Important prerelease limitations

RC4 passed 27 simulated-drive regression tests in the documented development workflow; **physical-drive acceptance tests are still required** before a stable release. Use only expendable removable storage with backed-up data. Formatting permanently erases selected volumes.

The portable executable requires Windows x64 and normal Windows administrator approval. It is not commercially code-signed or Microsoft Store certified; Windows may warn that the publisher is unknown. Do not disable security safeguards or trust unfamiliar certificates. Verify the official download checksum.

## Building from source

Requires the .NET 10 SDK on Windows. In this folder:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Pro.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Pro-GitHub-Release.ps1
```

The portable ZIP and SHA256SUMS.txt will be generated in `artifacts\github-release`. The MSIX packaging scripts remain for local development and Store experimentation; they are not the public distribution channel for this prerelease.

## Ownership and licence

Copyright © 2026 Patrick Tiley. Free personal and internal business use of the unmodified application is permitted by [FREE-USE-LICENCE.md](FREE-USE-LICENCE.md). Public source visibility does **not** permit resale, redistribution, sublicensing or commercial reuse of code or branding without written permission. See the licence for details.

Report issues through the repository's GitHub Issues page. RC4 is provided for development evaluation, not production-critical formatting jobs.
