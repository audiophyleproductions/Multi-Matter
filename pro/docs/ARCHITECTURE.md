# Multi-Matter Pro — architecture and private-source strategy

Status: Phase 1A v0.1.1 source review, 16 November 2026. NOT compiled or validated on Windows yet.
Free source pinned for comparison: commit `51c4addd5e97a20fc1dd7ae9906755d87d1f3b22` (read-only).

## Design constraints

* **Multi-Matter Free stays unchanged.** Treat public audiophyleproductions/Multi-Matter as a read-only reference. Never commit Pro code, package assets, test media or development CI to it.
* **Own private codebase**: separate directory, new Git history and private remote; do not make a branch of Free.
* **Own identity**: `MultiMatterPro.exe`, `MultiMatter.Pro.*` namespaces, `%LOCALAPPDATA%/Multi-Matter Pro`, and Pro-specific MSIX package identity retrieved from the *Pro* Partner Center Product identity page.
* **Source**: Free V1.0.1 `Storage.cs` drive detection + MSFT_Volume formatting retained in `Storage.FreeReference.cs`, intentionally changing the diagnostic log directory only. Its SD/microSD PCIe/SCSI detection must remain intact.
* **Design language**: distinctive Pro navy (#101722), blue (#3495FF), blue-charcoal panels (#1B2737) and native WPF Segoe UI. Free retains its orange design.
* **Runtime**: .NET 10 LTS, WPF, x64. Core engine deliberately has no WPF dependencies.

## Components and dependency direction

```text
MultiMatter.Pro.App (WPF, Windows-only)
  MainWindow.xaml/.cs: selection, user confirmation, progress, result view
  WindowsStorageAdapter: Free's proven Storage.Find/Storage.Format
  Store packaging & optional elevated broker (planned)
              |
              v
MultiMatter.Pro.Core (pure .NET 10)
  JobPlan + validation
  ManifestBuilder: recursive enumeration, symlink rejection,
                   relative-path collision detection, source SHA-256
  BatchJobRunner: independent per-drive asynchronous stage orchestration (no drive-count throttle)
                  streaming copies, SHA-256 readback, cancellation,
                  structured per-drive outcomes
  IRemovableStorage: check/format/eject adapter boundary
```

## Phase 1 operation matrix

| Operation | Format | Copy | Verify | Eject | Implementation |
|---|---:|---:|---:|---:|---|
| Format only | Yes | No | No | No | Wired to Free storage engine |
| Copy only | No | Yes | No | No | Wired |
| Verify only | No | No | Yes | No | Wired; compares existing files to source SHA-256 |
| Copy + verify | No | Yes | Yes | No | Wired |
| Format + copy | Yes | Yes | No | No | Wired |
| Format + copy + verify | Yes | Yes | Yes | No | Wired |
| Any successful job + safe eject | As chosen | As chosen | As chosen | Yes | Windows Shell Eject; live v0.1.4 D: SDXC and E: USB success, broader testing pending |
| Format + verify, without copy | Yes | No | Yes | No | Rejected: target was just erased |

## Rules implemented in starter

1. User explicitly chooses operations and individual targets.
2. Source inventory and SHA-256 hashes are completed before formatting begins.
3. Source files must not reside on any selected destination volume.
4. Selected destination snapshots must match current Windows disk + partition + volume identity; Free's boot/system/hidden/read-only exclusions remain.
5. **Format only after affirmative erasure confirmation** in the UI. Copy overwrites need separate affirmative confirmation.
6. **After formatting**, reacquire the same disk/partition with the updated volume identifier. Never assume a reused letter means the same disk.
7. Copy streams files in 1 MiB buffers to unique temporary files, flushes, then moves into place. Every file's relative path is retained.
8. Verification independently reads each destination and compares its SHA-256 with the preflight source hash. An unequal hash is failure, never success.
9. Per-drive copy/verify progress measures bytes read/written. Formatting progress is explicitly indeterminate because Windows' current provider does not give a trustworthy percentage.
10. One failed drive does not abort other drives. Cancellation is cooperative; Windows formatting cannot be safely interrupted partway.
11. Symlinks/junctions in source trees or destination directory paths are rejected.
12. A JSON results report is written locally in `%LOCALAPPDATA%\Multi-Matter Pro\Reports`.

## Remaining engineering work before production

* Validate **Windows actual build** (.NET 10 and Microsoft.Win32.OpenFolderDialog) and restore NuGet dependencies.
* End-to-end validation on real USB sticks, single and multi-slot SD readers, microSD, corrupt media and disconnections.
* Re-check target identity before each file to close the hot-swap window; add media lock and staged resume strategies.
* Add **real safe eject** using Windows device-instance mapping and an OS-confirmed eject operation; avoid ejecting an internal reader/controller if that affects other slots. Surface veto reasons.
* Determine the least-privilege architecture: main GUI `asInvoker`, broker elevation only for Format, or justify all-process elevation. The starter retains Free's `requireAdministrator` for format compatibility but does not make it a final recommendation.
* Persist detailed job event stream, checksum manifest, optional retry policy and partial-file recovery.
* Verify large files, FAT32 size limits, long path handling, case-collisions and partial writes.
* Reintroduce properly licensed logo/icon/sound assets from original owner-controlled files. The starter uses the branding colours but deliberately omits binary assets not available in this session.
* Add unit tests with an injected fake `IRemovableStorage`; run Windows hardware integration and WACK/MSIX certification tests.
* Security review: ensure no path escapes, elevation/IPC validation, no unsigned helper binaries or secrets in package.

## Future module boundaries

* `Imaging`: raw block-device read/write, sector-size detection, partition layout, cancellation/recovery, privilege isolation; substantially higher damage risk.
* `Health`: capacity read/write tests (explicit destructive mode), read-only diagnostics, device telemetry where supported; don't claim reliable SMART on all USB bridges.
* `Jobs`: presets, dependencies, scheduling, concurrency policy, retries, job queue and checkpoints.
* `Reporting`: JSON/CSV/HTML summaries, checksums, machine/device metadata with privacy controls, export.

The current simple `JobPlan`/`BatchJobRunner` is a foundation to refactor into stable versioned modules; do not expose internal formats as stable public APIs at this stage.

## v0.1.1 source-hardening changes and residual limitations

* Core runner has an `internal` test-only path resolver, exposed only to the friend test assembly. Production always resolves `DriveSnapshot.Root` as a real Windows drive-letter root.
* Copy streams calculate SHA-256 while reading source bytes; a changed source cannot replace an existing destination file even if its size and last-write timestamp are restored. This does **not** mean copy-only verifies physical destination bytes; users must enable the distinct readback verification stage.
* Target paths and ancestor reparse points are checked before creating directories and again before moving temporary files into place. There remains a narrow time-of-check/time-of-use window if another privileged process deliberately changes junctions during the transfer; hardened native handle-relative operations would be needed to close it fully.
* FAT32 file-size guard is checked before source hashing when formatting; on existing FAT32 copy-only targets, the actual DriveInfo file system is checked before copy.
* Insufficient partition capacity and Windows FAT32 >32 GiB requests fail before formatting. Available free space is checked before copying; combining formatting and copying may still format successfully then fail because an unusual post-format allocation/capacity state differs from the partition estimate.
* Overwriting a file requires enough free space for the temporary replacement before the old file is removed. This is conservative but preserves the old file when copy/validation fails.
* Unit/integration test harness only exercises the core with simulated target folders and a fake storage adapter; it is not proof of real Windows formatting, device identity or safe eject handling.


## Pro UI v0.1.2 and safe-eject adapter

`MainWindow.xaml` is a distinct navy/blue Pro skin with logical five-step configuration and a live
job summary; `WindowsStorageAdapter` delegates eject to the native `WindowsSafeEject` component,
which first checks `SafeEjectPolicy` in the core assembly. The adapter revalidates the
physical disk/partition/volume identity and refuses disks with multiple partitions.
ConfigMgr `CM_Request_Device_EjectW` is invoked only on the exact USBSTOR disk devnode.
The code neither walks to nor ejects a parent USB host controller or shared internal reader.
The OS can veto. An unsupported device is never silently labelled successfully ejected.

Future work: introduce a verified device topology model and platform-specific SD/microSD eject
strategies; isolate elevation into a narrowly scoped process before commercial distribution.

## v0.1.4 Windows Shell safe eject

The earlier USBSTOR-only ConfigMgr eject path is superseded by an opt-in Shell action that
invokes only the enumerated `Eject` verb for the *selected drive letter*, not an inferred
controller. `WindowsSafeEject` runs Shell COM calls on a dedicated STA thread, revalidates
selected volume identity and single-partition status, and observes removal for up to ten
seconds. Since Shell `DoIt()` has no success return, there is no unconditional success
path; stale/ready/ambiguous volumes fail closed. Internal SD/microSD are candidates only
when Windows actually publishes the verb. Windows physical testing is mandatory.

## v0.1.5 corrections and updated module status

Earlier sections above contain **historical** v0.1.1/v0.1.2 roadmap language; the v0.1.4 Shell Eject implementation supersedes the ConfigMgr USB-only preview, and the following is the current implementation baseline:

- `TransferMeter` uses `Stopwatch` per-drive/per-copy-or-verify stage, throttles event emission (~150 ms), calculates average throughput and provisional ETA. It never invents Windows format progress.
- `BatchJobRunner` now collects per-file `FileOutcome` records (relative path, SHA-256, status and bytes) as well as per-stage duration/file counts, and performs an additional pre-publication disk identity recheck.
- `JobReportWriter` exports local JSON, per-stage CSV and per-file CSV with formula-injection-safe CSV cell formatting. Current report formats are internal; they are **not** a promised stable API.
- v0.1.6: every selected drive starts an independent pipeline; no `MaxConcurrentDrives` setting or semaphore. `Prepare retry` does not start a job, avoids automatic reformatting and requires conscious reinspection.
- `WindowsSafeEject` Shell verb uses the exact selected drive after identity/single-partition validation and observes the volume removal rather than inferring success from a COM call. SD/microSD supported when Windows exposes the verb.
- `packaging/Build-Pro-MSIX.ps1` generates an unsigned x64 candidate from Pro-only assets and exact identity supplied by the owner; no Partner Center identity is hardcoded and restricted `allowElevation` is **not** approved by this tool.
- **Still pending:** Windows compilation of v0.1.6, live multifile performance testing, wider SD reader/eject failure tests, WACK and Store capability review, potential privilege separation.
