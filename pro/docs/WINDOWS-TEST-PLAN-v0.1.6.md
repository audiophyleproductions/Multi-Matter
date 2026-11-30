# Multi-Matter Pro v0.1.6 — Windows acceptance and safety matrix

## A. Build and UI (no media writes)

- Run `Test-Pro.ps1`, record the exact SDK version and all 26 test results.
- Launch and resize the blue WPF interface (100%/125%/150% DPI). Check compact buttons, correct checkbox state, source options, bandwidth disclaimer, and Review summary with all selected drives.
- Confirm v0.1.6 appears in title/header. Confirm Free remains installed and untouched.
- Run `Test-Device-Inventory.ps1` to view Shell Eject verb availability (read-only).

## B. Copy / verify, expendable devices

- Pick a 1–2 GiB varied test folder with nested directories, empty files and multiple file sizes. Retain an independent original hash manifest.
- Use USB drive and built-in SD/microSD reader. Select Copy + Verify without Format or Eject; run with both selected concurrently. Compare all hashes independently using `Get-FileHash` or `certutil`.
- Repeat with 4 or more connected expendable volumes if available; log models/controllers/USB hub. Observe per-drive progress, average transfer speed, ETA and file counts. ETA may fluctuate and should not be claimed as exact.
- Confirm JSON + stage CSV + file CSV were generated; audit file counts, bytes, SHA-256 and stage durations.
- Test an empty file and a nested Unicode filename, and a file larger than 4 GiB with exFAT only.

- Verify that every selected drive begins its own processing pipeline without a manually configured limit; check per-drive progress and reports. Shared hub throughput may fall with more drives.

## C. Safe eject

- Confirm automatic Eject on expendable USB, built-in SDXC and microSD. Verify removal state in Windows, safely remove each, and reconnect.
- Test a busy file handle (separate program holds a file open): Windows may veto; Pro must NOT report success if removal is unconfirmed.
- Do not rely solely on availability of the Eject verb; require observed unmount/not-ready.
- Test one-drive failure within a mixed batch: only successful drives may be ejected.

## D. Cancellation, failure, recovery

- Cancel during copy on expendable media; verify that temporary `.mmpro-*.partial` files are removed where possible, the source files are unmodified and Eject did not run on a failed drive.
- Test existing destination without Overwrite: failure must not change old content. Confirm Prepare retry selects failed drives, disables Format/Eject/Overwrite and requires an explicit Start.
- Simulate lost media via the automated fake-storage regression tests first. Only test physical unplug during a write on disposable media where corruption is acceptable; never unplug during Windows format on valued data.
- Test full or write-protected media; ensure error is per-device and another drive can complete.
- Verify source mutated mid-transfer causes failed stage, not success or eject.

## E. Format + copy + verify + eject

- After copy-only success, test entire workflow on expendable USB and SDXC. Confirm volume label/file-system and contents independently after reconnect.
- Test one failure after formatting and ensure it does not automatically retry a destructive operation.

## F. Store / release gate

- Supply exact Pro Identity Name and Publisher from Partner Center; never reuse the Free identity.
- Build candidate using `packaging/Build-Pro-MSIX.ps1`. Verify `MakeAppx` exits 0 and package assets/identity are correct.
- Run Windows App Certification Kit on installed candidate and check DPI, app capability, blocked executables and elevation warnings.
- Obtain restricted `allowElevation` approval; preferably plan a non-elevated UI and narrow privileged formatting broker.
- Test paid entitlement/transaction path and Store signing, install, update, rollback, uninstall, coexistence with Free, and Store-managed updates before submission.
- No release designation until tests, approval and certification pass.
