# Required Phase 1 Windows test matrix (not yet executed in this environment)

## First: automated simulated-drive gate (new v0.1.1)

Run `powershell -File .\Test-Phase1A.ps1` from the extracted project root with .NET 10 SDK installed. The script builds the WPF project but only executes a console test harness against temporary directories; it NEVER touches real media.

- [ ] All 13 scripted checks pass (copy, verify, corruption, overwrite, multi-drive errors, same-size source mutation, cancellation cleanup, simulated format stage, capacity protection, source-on-target rejection, file-size guard, invalid plans, symlink guard).
- [ ] Build succeeds without C# or WPF/XAML compiler errors.
- [ ] Save terminal output as test evidence; CI private artifact is not a replacement for hardware tests.

## Safe non-destructive tests first

- [ ] App starts with Pro name/paths and Free remains unmodified and simultaneously installable.
- [ ] Read-only discovery matches Free: USB sticks, USB reader, Realtek internal PCIe SDXC and microSD.
- [ ] System/boot/fixed disk/hidden/read-only partitions remain excluded.
- [ ] Verify-only compares unchanged source/destination; deliberate one-byte corruption fails and reports file name.
- [ ] Copy-only to expendable target; validate byte counts, folder structure, empty files, file hashes and temporary file cleanup.
- [ ] Existing destination refuses overwrite when unchecked; overwrite is allowed only when explicitly selected.
- [ ] Two target drives copy simultaneously; cancellation, source deletion, drive unplug, name collision, full disk, invalid paths all show failures.
- [ ] Mixed filenames: Unicode, case collisions, large files and very long paths.

## Destructive tests — EXPENDABLE MEDIA ONLY

- [ ] ExFAT and NTFS format-only operations; inspect resulting labels and Windows-visible capacity.
- [ ] FAT32 format on compatible <=32 GiB volume; larger volumes fail clearly.
- [ ] Combined format -> copy -> verify on two USB drives; repeat SD and internal microSD reader.
- [ ] Failure on one drive does not stop the other target; no false success after failure.
- [ ] Remove target during each stage in a controlled test; prove no drive-letter substitution.
- [ ] Format confirmation must identify every target correctly and not auto-run on restart.

## Safe eject (later Phase 1C)

- [ ] USB flash drive with OS ejection and OS veto (file open) scenarios.
- [ ] SD, microSD and multi-slot card readers; never eject the whole PCIe controller unintentionally.
- [ ] Ejection attempted only after successful requested steps, all handles closed; veto captured as explicit failed stage.

## Release

- [ ] x64 build succeeds on a Windows machine with .NET 10 SDK.
- [ ] MSIX uses reserved Pro name/publisher identity; no Free overlap.
- [ ] Windows App Certification Kit and local MSIX install/uninstall pass.
- [ ] Paid Store capability approval completed if `allowElevation` used.
- [ ] Pro source is absent from public GitHub and public releases.

## v0.1.2 addendum — UI and ejection preview

- Build via `Test-Pro.ps1`, verify **17 passed** (skips on filesystems without symlink permissions documented).
- Resize to min width and min height; inspect dark combo box, button sizing, step order and review summary.
- Verify disabled Volume Label/File system when Format is unchecked; source selection optional for format-only.
- With an internal Realtek/SCSI SDXC and Eject checked, the application must reject the job *before* erasure.
- Opt-in PnP safe-eject tests ONLY on spare single-partition USBSTOR media after reviewing selected identity.
- Confirm Windows veto surfaces as `Ejecting` failure; no success/"Ejected" when vetoed.
- Confirm a copy or SHA failure prevents an ejection call.
- Manually confirm the ejected USB disappears as expected from Windows; do not assume every device supports eject.
- Do not automatically eject shared USB multi-LUN readers, built-in SD/microSD readers or other unsupported PnP IDs.

## v0.1.4 Windows Shell Eject preview (not hardware validated)

1. Run the 20 simulated-drive checks; no device is touched during automated testing.
2. In the GUI check the drive rows for `Windows Eject available (preview)` on D: and E:.
3. Check that copying and verification still work with **Eject OFF** on expendable media.
4. Close Explorer and other programs accessing the target before the eject attempt.
5. Test safe eject on ONE spare USB drive first: **Format OFF, Copy ON, Verify ON, Eject ON**.
6. Test the integrated SDXC D: separately, also with **Format OFF** and spare media.
7. Confirm Windows actually unmounted each selected volume; the program must report
   failed eject if the letter remains ready or the state cannot be checked.
8. Test a busy-drive veto condition only after a successful basic eject test.
9. Reconnect the test media, refresh devices, and test two-target concurrency only
   when single-device behaviour is confirmed.

**Do not remove any drive on the basis of a return from Shell COM alone.**
