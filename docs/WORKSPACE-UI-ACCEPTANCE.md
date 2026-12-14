# Workspace design and acceptance

Goal: a calm, professional development launcher; one obvious primary action, short readable status and no decorative complexity. Preserve the verified connectivity and execution policies independently of presentation.

Design decisions:
- Persistent left navigation with native keyboard-accessible buttons, vector glyphs and an active-page indicator. Persian/Arabic/Hebrew content follows RTL; executable names, paths and diagnostic logs remain LTR.
- Matte smoky dark and warm off-white themes, consistent card edges and spacing, restrained teal accent reserved for primary action and progress.
- Home: one configuration card (client, route, project, conditional manual proxy), one connection/session status card with primary check-and-launch and secondary controls, independent recovery consent, diagnostics shortcut.
- Six-step progress visually segmented; no implication that progress completion proves actual model access. Session lifetime is distinct from readiness expiry.
- Keep native scroll and input access at small sizes or high contrast; do not hide content to remove a scrollbar. The standard-size home render previously had no extra scrollbar; compact/DPI behavior remains to be verified.
- Embedded launcher icons and shortcut target verified; separate Windows terminal icon belongs to the console host, not necessarily the launcher. Do not alter unrelated pinned shortcuts or external processes.

Acceptance:
- Review actual Windows render outputs for 1100x740 and 820x600, English and Persian, both themes, all four pages. 32 fixture images are required; visual review is not equivalent to a passing render count.
- On-device DPI 100/125/150/200%, keyboard navigation, focus visibility, high contrast, long labels, RTL, manual proxy field and taskbar identity; ensure no clipped actions.
- Verify primary action and route validation regression tests, recovery consent independence and no changes to active external sessions.
- No stable claim before real-device session soak and isolated recovery tests per RELIABILITY-GATES.md.
