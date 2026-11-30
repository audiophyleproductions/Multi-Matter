# RC3 — approved Pro branding and review summary polish

This private candidate uses the approved original blue icon artwork, rendered into a consistent Windows multi-size `.ico`, WPF header mark, Windows Start/tile assets and Store branding. It replaces the former complicated logo in every application/packaging asset while retaining Pro's identity and functionality.

## Review job summary

Old: `6 drive(s) · 1 source selection(s) · all selected drives run concurrently · Format → Copy → Verify SHA-256 → Safe eject`

New: `6 drives · 1 source | Format → Copy → Verify SHA-256 → Safe eject`

The singular and plural forms are chosen automatically, including zero selections. The separate USB hub bandwidth notice remains intact in Operations & options. The format/copy/verify/eject engine and RC2 COM eject fix are unchanged.

## Release gate

The icon was created specifically for this project, but generated artwork alone is not proof of legal exclusivity; carry out an image-similarity and trademark clearance check before commercial publication.

Local Windows compilation, package signing, install/launch, taskbar/Start menu small-icon inspection and the regression suite are required. Package version remains 1.0.0.0 for this RC; uninstall the previous Pro test package before reinstalling. Do not publish any Pro source in the Free repository.
