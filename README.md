<div align="center">

# Multi-Matter Pro

### Free Windows USB & SD Card Management

**Format. Copy. SHA-256 Verify. Safely Eject.**

Prepare multiple USB drives and SD cards in one job.

**[DOWNLOAD MULTI-MATTER PRO V1.0.0](https://github.com/audiophyleproductions/Multi-Matter/releases/tag/pro-v1.0.0)**

Windows x64 | Completely free | No subscriptions

[Pro Source and Documentation](https://github.com/audiophyleproductions/Multi-Matter/tree/multi-matter-pro-stable/pro) |
[Report a Bug](https://github.com/audiophyleproductions/Multi-Matter/issues)

</div>

---

## Why Multi-Matter Pro?

Multi-Matter Pro is a free Windows utility designed
to simplify preparing multiple removable drives.

### Free Edition Features

- Batch format USB drives, SD cards and microSD cards.
- Copy selected files to multiple drives.
- Verify copied files using SHA-256.
- Combine formatting, copying and verification.
- Process multiple drives concurrently.
- Monitor individual drive progress and results.
- Safely eject completed devices.
- Export JSON and CSV reports.

### Install Multi-Matter Free V1.0.1ation

1. Download the latest stable Pro ZIP from the link above.
2. Download SHA256SUMS.txt from the same release.
3. Verify the ZIP checksum using PowerShell.
4. Extract the entire ZIP.
5. Launch MultiMatterPro.exe.
6. Approve Windows UAC if appropriate.

**Windows SmartScreen notice:** The application is
currently unsigned. Windows may show an unverified
publisher warning. Verify the official download and
scan it before running. Never bypass a malware detection.

**Important:** Formatting permanently erases data.
Always check selected drives and maintain backups.

Multi-Matter Pro is free for personal and internal
business use under its proprietary free-use licence.

---

## Multi-Matter Free V1.0.1 - Lightweight Edition

Want just the original batch formatter?

**[Download Multi-Matter Free V1.0.1](https://github.com/audiophyleproductions/Multi-Matter/releases/tag/v1.0.1)**

The original Free edition is still available for users
who only need straightforward removable-drive formatting.

The following sections document this lightweight edition.

---
## About the Original Multi-Matter Free Edition

A pile of USB sticks? A handful of SD cards? Multi-Matter makes repetitive removable-media formatting a much less repetitive job. Choose your drives, choose the file system, give them a common label, and format in a batch—using one straightforward Windows interface.

No command-line gymnastics, subscriptions or accounts. Just a purpose-built tool that does the job.

## Install Multi-Matter Free V1.0.1

1. Open the [V1.0.1 release page](https://github.com/audiophyleproductions/Multi-Matter/releases/tag/v1.0.1).
2. Under **Assets**, download `Multi-Matter_Setup_1.0.1.exe` (if listed).
3. Run the installer and follow the setup wizard.
4. Start **Multi-Matter** from the Start Menu and approve the Windows administrator prompt when required.

> **Important:** Formatting erases existing files on selected volumes. Always check drive letters and capacities and back up anything important first. Test unfamiliar devices with expendable media. The installer is currently unsigned and Windows SmartScreen may warn about an unrecognised application.

## Free Edition Features

- **Batch formatting:** Select multiple removable volumes in one go.
- **USB, SD and microSD:** Detects eligible volumes that Windows classifies as removable, including cards connected through compatible internal readers.
- **Select All / Deselect All:** A single toggle for selecting or clearing the drive list.
- **exFAT, FAT32 and NTFS:** Choose the file system supported by Windows for the selected volume.
- **Shared volume label:** Apply one optional name across selected drives.
- **Drive safeguards:** Rechecks identities, excludes protected boot/system volumes and asks for confirmation before formatting.
- **Progress and results:** Per-drive status, refresh and diagnostics.
- **Optional completion sound:** Enable or disable it, save the preference and use **Test Sound** without formatting anything.
- **Simple desktop UI:** Charcoal-and-orange native C# WPF application.

## Using the Free Edition

1. Insert your removable USB drives or SD/microSD cards.
2. Launch Multi-Matter and check each displayed letter, label and capacity.
3. Select individual volumes or click **Select All** (which changes to **Deselect All** when everything is selected).
4. Choose exFAT, FAT32 or NTFS, and optionally set a common volume label.
5. Click **Format Selected**, review the erase confirmation, and proceed only if the selections are correct.
6. Review the results when the batch finishes.

## Compatibility and limitations

- Windows 10/11, x64; administrator approval required for formatting.
- Formats existing volumes, not partition layouts or whole physical disks.
- Eligibility is based on Windows removable-drive classification plus protection checks; some hardware may be classified differently and not appear.
- Windows' FAT32 formatting tools may not support larger volumes or every device/file-system combination.
- Storage operations are destructive; disconnects, faulty media and controller-specific behaviour can still cause errors.

## Completion sound

Use **Play sound when batch finishes** to enable or disable the notification. Click **Test Sound** to check playback. Your preference is saved.

The public source repository does not include the privately supplied completion audio. Redistribution of an embedded sound requires the appropriate rights. See [third-party notices](THIRD_PARTY_NOTICES.md).

## Building the Free Edition from Source

Install a compatible .NET SDK (the project targets .NET 8), then run in the repository root:

```powershell
dotnet publish USBFormatter.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -o dist
```

The self-contained build is produced at `dist\MultiMatter.exe`. A Windows installer can be built using the included `Build-Installer.cmd` and Inno Setup project; see [installer instructions](INSTALLER_README.md).

## Support and security

- [Report an issue](https://github.com/audiophyleproductions/Multi-Matter/issues) — remove sensitive disk identifiers from logs before sharing.
- [Security policy](SECURITY.md)
- [Changelog](CHANGELOG.md)
- [Third-party notices](THIRD_PARTY_NOTICES.md)

### Windows Installation and Security

Multi-Matter is a free, independently developed Windows utility.

The current GitHub installer is not digitally signed with a commercial code-signing certificate. Consequently, Windows SmartScreen may display an unfamiliar-application warning, and User Account Control may identify the publisher as unknown.

Always download Multi-Matter from the [official GitHub Releases page](https://github.com/audiophyleproductions/Multi-Matter/releases/tag/v1.0.1).

A SHA-256 checksum is provided with each release to help verify the integrity of the downloaded installer. Verify the checksum against the value published in the official release before installing.

Multi-Matter requires administrator privileges to format removable storage devices.

**Never install a copy obtained from an unknown or unofficial source.**

## Licence

**Copyright © 2026 Patrick Tiley. All rights reserved.**

Multi-Matter is **source-available**, not OSI-approved open-source software. The [Multi-Matter Software Licence V1.0](LICENSE) permits personal, educational and authorised commercial use, subject to its conditions. Reselling the software, charging for access, unauthorised redistribution, advertising-monetised derivatives and reuse of protected source or branding require separate written permission.

**Free to use. Not free to exploit.**
