# Multi-Matter Pro — 1.0.0 RC1 Store MSIX candidate

Store reservation details are locked in `StoreIdentity.json` and the ready-to-inspect `Package.appxmanifest.Store.xml`. All files belong to Pro; nothing has been uploaded or changed in Free.

## On your Windows development PC

1. Run the regression suite from the package root:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Pro.ps1
   ```

2. Install the **Windows 10/11 SDK** if `MakeAppx.exe` is missing; the .NET SDK alone is insufficient.

3. Build the unsigned Store submission **candidate**:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\packaging\Build-Pro-MSIX.ps1
   ```

4. On success, inspect `artifacts\pro-msix-staging\AppxManifest.xml`, the `artifacts\MultiMatterPro_1.0.0.0_x64_UNSIGNED.msix` and its SHA-256 checksum. The script **does not** sign, install, or submit the package.

5. For local packaged testing, obtain a trusted test signature matching the identity (or use an isolated test identity). The exact Store-identity unsigned candidate is intended for Partner Center, not ordinary direct installation. Do not alter the reserved publisher in the Store candidate for development tests.

6. Obtain **restricted allowElevation** approval. Current Pro uses `requireAdministrator` in `app.manifest`, so **all Pro launches elevate**, including copy-only jobs; this must be described accurately. A non-elevated front end plus elevated broker remains preferable for a future security refactor but has **not** been implemented in RC1.

7. Complete Windows App Certification Kit tests, Store listing/privacy URL, multi-drive regression and packaged physical USB/SD tests before any commercial submission.

## Store identity

- Identity Name: `PatrickTiley.Multi-MatterPro`
- Publisher: `CN=FF1B8465-DEDC-4581-9F9C-306E885817EE`
- Publisher display: `Patrick Tiley`
- Store ID: `9NW99RJZW0RQ`
- PFN: `PatrickTiley.Multi-MatterPro_mpa51xbzz3jj6`
- Package version: `1.0.0.0`

The Store ID and PFN are **not** inserted as XML manifest fields. Partner Center associates them using the reserved Identity Name/Publisher and the developer account.

References:
- https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations
- https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion
- https://learn.microsoft.com/en-us/windows/msix/package/unsigned-package
