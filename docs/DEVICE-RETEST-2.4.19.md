# 2.4.19 device retest gate

2.4.18 failed the owner's actual device test; green CI did not establish live service connectivity. Do not mark the previous release as accepted.

Reported defects:
- Codex controls appeared with Claude controls and vice versa.
- Connection state was unclear; actual operation was unsuccessful.
- Earlier reports included CLI discovery failures, Codex Doctor not confirming HTTP and WebSocket after successful public HTTPS and local login, taskbar icon issues, and slow or unstable behavior.

Implemented in this iteration:
- OpenAI group owns Codex Desktop and Codex CLI rows; Anthropic group owns only Claude Code. Selected provider determines visible group.
- Every tool has a visible evidence label and status color. Grey means unchecked, teal checking, red failure, amber partial/unknown, green confirmed Codex readiness (not a model response). Desktop discovery and Claude local auth/HTTPS are not proof of live model access.
- Per-client process observers and session labels no longer overwrite each other. Explicit Open remains separate from checks.
- Added provider visibility/geometry/state tests, translation fixtures and separate Claude home render coverage, with actual dimensions recorded. Final test candidate source dea975bf306a38fb84c71bf4fc46a036f5417120; Windows run 47189790079. This documentation commit does not alter runtime code.

Device acceptance still required:
1. Open from Explorer. Verify sidebar vector icon and launcher taskbar icon separately from CLI console.
2. Select Codex; only its two rows appear. Select Claude; only its row appears.
3. With the existing authorized Windows route, run each check separately. Record the displayed evidence and use local Save diagnostic report if it fails. Never change route automatically or retry access denials.
4. Explicitly open the official client and confirm a normal model response inside it. Check that no client opens merely because diagnostics complete. Do not infer model access from local auth.
5. Check natural disconnect/recheck, switching tools, and 60-minute ordinary usage. Measure startup and UI response on the actual device.
6. If installation discovery fails, verify official installation and use official setup. Opt-in isolated npm repair only for supported existing packages. No forced installations or account changes.
7. Do not distribute unsigned preview as stable production. Real device, live provider, recovery and DPI acceptance remain open.

No new device diagnostic report for the failed 2.4.18 test was available at review; exact live failure cause is not established. Do not claim all connection issues are fixed.
