# Release gates

Current status: buildable integration preview, unsigned, on a draft PR. [Build evidence](BUILD-EVIDENCE.md).

Completed at preview scope: Windows CI compilation, 369 offline assertions plus 12 isolated installation assertions and application control-state smoke test. Not a comprehensive security audit.

Required before stable:
- Full scope and license/provenance review and secret scan; reconcile previous offline prototype with current implementation.
- Windows 10/11, DPI, accessibility and repeated start/stop matrix.
- Stale and absent proxy, system proxy/PAC, authorized direct/OS-managed route, IPv4/IPv6 and reboot/reconnect scenarios.
- Real Codex CLI, Desktop and Claude Code user-authorized tests. Registered Desktop activation alone is not network validation; no claim of manual proxy inheritance.
- Stress tests for native process isolation, cancellation and parent job compatibility; independent security review.
- Production installer review, independently authenticated release integrity, signing, safe update design and maintainer approval. Hash-verified preview installation is implemented and CI-tested. In-app release discovery and gated signed download/staging code are implemented; production publisher enrollment, real signed-update activation tests and certificate rotation remain incomplete. Independent vector Launch Mark replaces the earlier provisional V-and-dot; owner approval recorded; final visual verification remains pending.

Public CI must never use real user credentials. Do not promise account-ban prevention or bypass provider controls.

MSIX packaging proof and sanitized device-readiness report are CI-verified. Actual Store product identity, account verification, package certification/signing and packaged-runtime/Store-update tests remain outstanding. Standalone publisher enrollment and signed updates remain separate blockers. See [Store and device acceptance](STORE-AND-DEVICE-ACCEPTANCE.md).

2.4.4: GUI local inventory and copyable sanitized report implemented; actual GUI device acceptance pending. The previous WinGet Claude package download returned HTTP 403; installation remains blocked externally, with no alternate source or access-control workaround. Production signing, signed update and full client acceptance still required.

2.4.5: six-page workspace and state-dependent update UX implemented. Automated UI smoke and update-state assertions passed. Actual user-device appearance, DPI/accessibility, usability and signed end-to-end update remain unverified; publisher enrollment remains mandatory.

2.4.6: four-page workspace and consolidated settings, Persian RTL, German and English interface; 238 offline/install assertions passed. Actual device translation/layout review and production signing remain pending.

Owner decision 2026-12-03: defer signing for unsigned preview milestone only. Production stable and executable auto-update gates unchanged. See [unsigned milestone](UNSIGNED-MILESTONE.md).

2.4.9 unsigned preview handoff: verified 381 assertions, graphical installer core and 16-language smoke, manual preview metadata/availability controls. The official preview index now references the successful 2.4.9 artifact. See [handoff](HANDOFF-2.4.9.md). Freeze features and resolve actual device failures before a new build. Signing deferred for this milestone only; remaining real-device, service and independent review cases stay open.
