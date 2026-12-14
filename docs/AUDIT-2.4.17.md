# 2.4.17 device-test candidate (2026-12-03)

Verified candidate: 56ca1bafe9aaddec6a8ec67a50ea52ffc9523b06. Windows run 47182206613 succeeded. Executable SHA-256 cbc5ef29f47ae7b6d108116580edcd8587d193c12aa08889e27a8d312c181e4c. ZIP artifact 15765215731, SHA-256 4e04b9a93cf05009259ac4a13884811aee758fbce3ba4c9fa0b2b206b5f5d33c. Downloaded archive and manifest independently matched the CI hash. 739 counted assertions across 17 C# harnesses and installation tests, plus GUI smoke, readiness, icon and packaging checks.

## Scope and findings
Repository tree inventoried. Focused source review covered route resolution, curl response classification, official authentication/Doctor, CLI discovery, process containment/observation, preference storage/recovery, graphical activation, update metadata/trust/activation, preview installation, readiness reporting, custom controls, affected Dashboard paths and PowerShell/Python build scripts/workflows. This is not a completed independent line-by-line audit of every source/test/translation, nor proof of absence of defects.

- System mode now preserves uniformly direct or uniformly proxied Windows policy. Mixed policies remain unsupported; no automatic alternate route.
- Main graphical action requests registered official Codex Desktop activation; CLI is separately labelled. Desktop model/network status is not inferred from activation. Manual CLI proxy cannot be promised for Desktop; no native Claude graphical adapter has been implemented.
- Local inventory and route resolution moved off UI thread, notification dispatch coalesced, launch reentry guarded. No benchmark or real-device latency measurement yet.
- Connection indicator uses actual readiness state, not model inference or a live CLI process. Local reports retained, repair consent remains explicit.
- Constrained centered workspace column; 48 render outputs generated. Inspection showed requested 1920x1080 top-level window was clamped by CI virtual desktop (one inspected image was 1044x788). Do not claim real 1920x1080 coverage from filenames. Subsequent test-only commits c29e212 and 9a05b48 add isolated wide/compact panel fixture and record actual render dimensions. Run 47182602962 pending when recorded.
- Preview staging rejects redirected ancestors; this does not establish protection from every filesystem race. Signed update path remains disabled without enrolled trust.

## Remaining acceptance
Real Windows user device: graphical activation, actual Codex and Claude access, natural disconnect/reconnect, one-hour soak, DPI/fullscreen/keyboard/taskbar icon, recovery against actual incomplete packages, startup and response latency measurements, comprehensive independent source/security audit. Unsigned preview only; no stable publication or preview index change. Do not equate any previous positive model reply with sustained connection.
