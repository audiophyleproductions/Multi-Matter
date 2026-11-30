# Multi-Matter Pro commercial implementation roadmap

## Phase 0 — isolate product and baseline

- [x] Identify Free source algorithm and baseline public repository.
- [x] Produce independent Pro source directory and private-only build workflow.
- [x] Separate Pro executable and application-data directory.
- [ ] Create an **actually private** git repository under the owner's account; do NOT fork or branch Free publicly.
- [ ] Freeze a hash-identified Free v1.0.1 tag/commit for traceability, and compare formatting/SD reader behaviour on Windows.
- [ ] Import logo, icons and privately licensed completion sound from owner-controlled originals.
- [ ] Enter the real reserved Pro package Name/Publisher/PublisherDisplayName from Partner Center.

## Phase 1A — independently usable file tools

- [x] Source file/folder selection, recursive manifest and case-insensitive relative-path collision detection.
- [x] Source SHA-256 preflight manifest.
- [x] Streaming batch copy with per-drive byte progress and temporary-file cleanup.
- [x] SHA-256 readback; verify-only and copy+verify job combinations.
- [x] Structured results, JSON report, independent target outcomes.
- [ ] Unit test using fake volumes and file fixtures; verify 0-byte and >4 GiB files.
- [x] Recheck Windows media identity before each new file.
- [ ] Add stronger media locking/hot-swap protection, collision policy, retries and better error codes.

## Phase 1B — combined format/copy/verify

- [x] Format stage integrated through isolated Free code adapter.
- [x] Post-format disk+partition reacquisition; don't trust letters alone.
- [x] Operation switches support independent or combined stages.
- [x] Formatting and overwrite confirmation UI.
- [ ] Run 40+ drive stress test on Windows, mixed USB/SD/microSD, internal Realtek PCIe reader.
- [ ] Test power-loss, media removal, FAT32 file-size constraints, inaccessible source files, and full disks.
- [ ] Implement accurate time-independent progress semantics and screen-reader feedback.

## Phase 1C — safe eject and commercial hardening

- [ ] Implement device-class-aware safe-removal service using ConfigMgr PnP mapping; return explicit veto reasons.
- [ ] Avoid ejecting internal multi-slot reader/controller by mistake; if unsupported, offer clear 'cannot eject safely' result.
- [ ] Only eject when all requested stages succeeded for that destination and handles are closed.
- [ ] Add trustworthy manifest report, user-visible error details, retries and consistent results view.
- [ ] Refactor elevated operations to a narrowly scoped helper or complete policy review of whole-process elevation.
- [ ] Complete Windows tests and certification-kit run. No sellable release until these pass.

## Phase 2 — drive imaging/cloning

Build verified, opt-in whole-disk imaging, clone-to-same-or-larger geometry, physical-device boundary controls,
sector-size and GPT/MBR checks, sparse images when safe, two-confirmation destructive UI,
image integrity and restore tests. Distinct privileged component required.

## Phase 3 — health/capacity testing

Provide read-only identity/health reporting, surface available SMART only where supported,
add explicitly opt-in full-capacity write/read verification for counterfeit detection,
warn that full-capacity tests can be destructive and flash wear is real.

## Phase 4 — advanced jobs

Implement named profiles, queuing, per-device policy, stage dependencies, retry/backoff,
concurrency tuning, resumable copying where integrity guarantees can be preserved, and history.

## Phase 5 — reports, release and updates

Implement exportable CSV/JSON/HTML reports, file hash manifests, audit history and privacy controls.
Attach reserved Pro Partner Center identity, separate paid listing and package signing strategy,
preflight WACK, validate admin capability approval, Store flight/testing, paid production release.

## Commercial release acceptance criteria

1. Free and Pro install side-by-side, retain separate storage/settings, and neither updates/uninstalls the other.
2. No Pro source/CI artifact/paid package is published in Free's public repository.
3. Copy + SHA-256 verify succeeds on at least two USB targets concurrently and built-in SD/microSD readers.
4. Injected corruption produces a visible failure, blocks optional eject, and appears in report.
5. Disconnects and insufficient storage do not silently report success or overwrite a different device.
6. Format/copy/verify toggles produce only the selected stages.
7. Safe eject returns OS-confirmed success or a truthful failure/veto; never assumes success.
8. Paid MSIX package identity is exactly reserved Pro identity, signed/distributed via Microsoft Store and separately certified.

## v0.1.2 progress snapshot (source written, Windows validation pending)

- [x] Replace orange with blue, use compact fixed-size header controls and dark selectors.
- [x] Restructure screen to Source → Targets → Operations → Review → Process.
- [x] Add per-drive copy/verify throughput and rough ETA to stage progress.
- [x] Add strictly gated USBSTOR disk PnP safe-eject request with OS veto reporting.
- [x] Block unknown and internal SD/microSD reader eject operations at preflight.
- [x] Add simulated eject success, veto, failed-copy-blocks-eject and device ID policy tests.
- [ ] Compile UI and all 17 tests on Windows.
- [ ] Validate USBSTOR safe removal on representative actual hardware and negative PnP veto tests.
- [ ] Determine and test safe SD/microSD ejection without removal of shared internal reader controller.
- [ ] Create distinct Pro icon, visual accessibility review and DPI check.


## v0.1.6 status — 16 November 2026

Historical v0.1.5 source included configurable concurrency. v0.1.6 removes the control and drive-count cap: every selected drive starts independently. The live Windows build/test, device stress, and Store approval gates remain outstanding for v0.1.6. Future advanced imaging, capacity and health modules remain separate phases.
