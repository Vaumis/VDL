# VAUMIS Dev Launcher 2.4.9 — unsigned preview handoff

**Automated verification passed; real-device acceptance outstanding.** Windows signing is deferred by the owner. This is not a signed stable release, a Microsoft Store certified package, or an assurance of service access.

- Source commit: `20f32de41f78fcb6388cf0dfa87463b4f23ff622`
- [Windows verification](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297) — 381 assertions (369 core + 12 isolated installation)
- [Download standalone ZIP](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297/artifacts/15748798950) — expires 2026-12-10T16:27:53Z; GitHub login may be required.
- EXE SHA-256 (from successful CI): `de19f2ddc0c01bb4a396562293bf18b66996e8be4e41efc842ea7873d7a157ad`
- ZIP archive SHA-256 (GitHub artifact digest): `ed7e8e4d5facce135fee48f20ccc56c8dbc3f706b447f8bfa7c5bbd082a833e1`

## Install and use — no downloaded PowerShell script required

1. Review the build evidence and extract the ZIP. Verify the executable hash against the recorded value independently before running. The checksum detects mismatch, not publisher identity. Respect Windows security warnings and do not change execution policy or disable protection.
2. If Windows permits execution, open the launcher. In Settings, select language and theme, and save preferences. Use **Install preview** and enter the expected SHA-256 above. This makes a separate per-user Start menu shortcut; previous files remain. No elevation is required.
3. Use the Preview shortcut. On Clients, confirm local installations. On Connection select an authorized network route and a real project directory; in Home use Check environment. Launch is enabled only after the required fresh checks. Use the registered Desktop action in Connection > Advanced only when available; no guarantee of Desktop network inheritance.
4. In Settings, Check now compares the official preview index; Download preview opens an official browser page only for a newer nonexpired artifact. It never silently executes or installs a downloaded file. This version's index points to 2.4.9, so no newer preview should be reported when that index is reached successfully.
5. For support, use Settings > Privacy and diagnostics > Create local report. Do not submit credentials or raw account data.

## Device acceptance checklist (not yet executed for 2.4.9)

| Test | Expected | Current |
|---|---|---|
| Open preview / verify SHA-256 | Correct version/hash and Windows permits execution | Pending |
| Install preview and Start shortcut | New shortcut opens the same verified version; old versions retained | Core tested in CI; actual dialog pending |
| Persian RTL, English, other locales, dark/light, keyboard and DPI | No clipped controls; saved settings restore | Automated smoke only |
| Settings > Check now | Current index returns no newer preview; download disabled | Synthetic smoke only; actual network pending |
| Codex CLI | Fresh authorized check, then launch; account/model status handled by official client | Prior 2.4.3 inventory, earlier CLI launch observed; quota prevented model response |
| Codex Desktop | Registered activation and actual connection checked separately | Prior registration only |
| Claude Code | Official client installed and permitted access; no alternate download on 403 | Prior official download denied; not tested |
| Sleep/reboot/network changes and cancellation | Stale lease invalidated; existing sessions remain | Automated cases only; device stress pending |
| Independent security/accessibility review | Findings addressed before stable distribution | Pending |

Feature freeze: do not add speculative features during handoff. Retest actual failures first. Signing, signed executable updates and Store certification are separately deferred. Public stable release must not be asserted from CI alone. Release creation/upload is not performed here; the tested GitHub Actions artifact and official preview index are the delivery path for this milestone.
