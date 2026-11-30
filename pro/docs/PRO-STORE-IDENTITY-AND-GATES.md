# Store identity and commercial RC1 release gates

The screenshot supplied 2026-11-16 from Partner Center contains the exact values recorded in `packaging/StoreIdentity.json`.

**These are public package identifiers, not authentication credentials.** Do not store API credentials, certificates, private keys or signing passwords in source control.

## Validated previously

- Windows v0.1.6 solution built successfully and all **26/26 simulated tests passed** in user-provided PowerShell output.
- User confirmed real device format/copy/verify/eject on D: built-in SDXC and E: USB in earlier v0.1.4 testing.
- RC1 changes only packaging identity, version metadata, two WPF preview labels and validation-script banner; the core processing implementation is unchanged.

## Still required

1. Run all 26 tests from this exact RC1 source on Windows and build its actual unsigned MSIX candidate.
2. Get Microsoft approval for `allowElevation` prior to Store submission; current executable always elevates and only format operations are destructive. Explicitly describe the current actual implementation, not a planned broker.
3. Test a **signed test build** of the packaged app on USB and SD/microSD; verify launch/elevation, logging, app data, File Explorer Eject, and side-by-side installation with Free.
4. Run Windows App Certification Kit, including DPI, packaging, API and startup tests.
5. Complete Store listing, screenshots, pricing, terms, a published privacy-policy URL and support information.
6. Confirm Store requirements and any account-level restricted capability preapproval; only then submit RC1 for certification.

## Restricted elevation justification (accurate to current RC1)

Multi-Matter Pro is a user-initiated removable-storage preparation and duplication utility. Its current desktop executable requests Administrator elevation at launch because it includes a Windows storage formatting implementation that invokes the Windows Storage `MSFT_Volume.Format` operation. While all launches presently request elevation, no media is formatted without the user's explicit selection and a separate destructive-operation confirmation. The application rechecks the selected removable device identity, rejects protected/system volumes, and prevents a failed copy/verification job from automatically ejecting the media. Copying and SHA-256 verification are not inherently privileged; reducing privilege scope by splitting the privileged formatter into a narrow broker is planned, but is not yet part of this candidate. The requested capability is `allowElevation` alongside `runFullTrust`.

Because `allowElevation` is strictly controlled, contact `reportapp@microsoft.com` in advance for guidance and provide the same explanation in Partner Center restricted-capability review. Approval must not be assumed.
