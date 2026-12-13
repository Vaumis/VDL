# VDL display brand (2.4.45 candidate)

Owner-approved display name: **VDL** (VAUMIS Dev Launcher). Use VDL consistently in the window title, sidebar next to the approved icon, update and installation dialogs, diagnostics filename, builder and Store display name. The abbreviation is invariant in all 16 UI languages. New shortcuts are VDL or VDL (Preview) depending on installation channel.

Compatibility: preserve the existing executable filename, AssemblyProduct, publisher, package identity, repository, resource identifiers, preferences/install paths, update validation and manifest product identifier. These are technical identities, not UI branding. Existing legacy shortcuts are not deleted or overwritten; a newly installed VDL shortcut can coexist with them. No account, settings or existing version is migrated or removed. The approved vector icon is unchanged.

The 2.4.45 candidate also includes the Claude CLI follow-up from 4bd7a7f. Published 2.4.44 binaries remain unchanged. Full Windows validation and live-device acceptance remain separate gates.

## 2.4.46 visual refinement
Owner requested removal of the silver outline, a lighter harmonious background and a more distinctive wordmark. The new slate palette and mint/teal wordmark supersede the previous appearance; technical identities remain unchanged. No provider logic changes.

## 2.4.47 scope correction
Owner rejected the global slate theme change. Restore the exact 2.4.45 application/control palette; keep the 2.4.46 frameless slate icon, wordmark, layout and light theme. The icon tile is not a shared application palette token. No provider or update logic changes. Regression tests assert the original charcoal canvas, rail, card and navigation colors independently of the icon tile.

## 2.4.48 icon-only color adjustment
The owner supplied a solid #191B1E reference and requested a mild blue undertone for the icon background only. Selected #20262E (RGB 32,38,46). Both SVG masters, generator validation and raster assertions agree. No frame, arrow geometry, wordmark, layout, application theme, provider or update logic changes. The exact 2.4.45 charcoal palette regression remains in place.
