# Microsoft Store Pro package — release gates

This bundle supplies an MSIX **candidate builder**; it does not contain a Store-certified or signed package. The Pro Store identity is reserved
but exact Name/Publisher/PublisherDisplayName have not been supplied in this session.
Never substitute `PatrickTiley.Multi-Matter` from Free into the Pro package.

## Packaging approach

1. Open `MultiMatterPro.slnx` using a compatible Windows Visual Studio installation with the .NET 10 SDK and Windows packaging tools.
2. Add a **Windows Application Packaging Project** under this **private** solution.
3. Add `MultiMatter.Pro.App` as the packaging project's desktop-app reference.
4. Associate packaging project with the reserved **Multi-Matter Pro** app in Partner Center, or copy Product identity fields exactly from its Product identity page.
5. Start with `runFullTrust`. If keeping `requireAdministrator` or elevating on demand, request/justify `allowElevation` before Store submission. Its approval is NOT automatic.
6. Use the Pro tile images in `packaging/Assets` and, if desired, invoke `packaging/Build-Pro-MSIX.ps1` with the exact reserved Pro identity and publisher. Candidate version defaults to 0.1.5.0; choose a deliberate Store version later.
7. Validate the generated MSIX manifest, signed installation path, x64 runtime dependencies, local install/uninstall, side-by-side coexistence, WACK, and Store processing on a private flight before commercial submission.
8. Submit via Partner Center. Microsoft Store signs MSIX for Store delivery; privately distributed/sideloaded packages require trusted signing or appropriate test certificates.

## Privilege decision

The initial source retains Free's `requireAdministrator` executable manifest to reuse its formatting function during development. This means even **copy-only** runs will request elevation until refactored.
The **recommended production design** is unelevated WPF UI and copy/verify engine + a narrow elevated broker only for formatting, imaging and protected device operations. Broker must validate every request: allowed removable device, fresh identity, requested stage, consent, and caller. Never run arbitrary command lines or accept arbitrary paths from IPC without validation.

## Restricted-capability justification draft (to adapt in Partner Center)

"Multi-Matter Pro performs user-requested removable-media management operations. Its formatting and future direct disk operations invoke Windows storage APIs that require administrator privileges. Elevation is requested only for explicitly confirmed privileged media operations. The application revalidates the selected removable disk and partition, excludes system/boot/protected volumes, and provides a clear data-erasure confirmation. Ordinary file copying and SHA-256 verification do not require elevation in the intended production architecture."

Microsoft documents that `allowElevation` is restricted and Store approval has strict criteria. Seek advance guidance at `reportapp@microsoft.com` before assuming acceptance.

## Intellectual-property and licensing controls

* Private source repository, restricted collaborators, branch protections, secret scanning, least-privilege CI credentials, signed release tags, no public code artifacts.
* Pro source is all-rights-reserved, with distinct commercial EULA and app privacy information. Continue original Free code licence notices and third-party attributions.
* Microsoft Store **paid** listing handles purchase/distribution entitlement. If adding in-app licence checks, test offline scenarios carefully; client-side code obfuscation is not reliable security by itself.
* Keep keys out of repositories/build logs. Protect build credentials and remove debugging symbols from public distribution as appropriate.
* Do not commit the original Free MSIX under the public source tree or to a Pro git history unless owner-controlled rights and binary provenance are documented.

Reference documentation:
- https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/dotnet/package-app
- https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations
- https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist

## v0.1.5 candidate build (new)

Once the Pro package identity is available, a Windows SDK `MakeAppx` candidate can be generated without adding a Visual Studio packaging project using the script in `packaging/`. The script stages self-contained .NET 10 output, writes a validated Pro-only manifest, and creates an unsigned x64 `.msix`. It does not install, sign or submit the candidate. Store-signing and restricted-capability approval are still separate gates; no assumptions about successful Store approval should be inferred from a successful MakeAppx run.

Microsoft documentation: https://learn.microsoft.com/en-us/windows/uwp/packaging/create-app-package-with-makeappx-tool
