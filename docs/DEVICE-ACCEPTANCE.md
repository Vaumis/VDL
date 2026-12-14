# User-device acceptance procedure

Status: IN PROGRESS. Some observations from a real Windows device are recorded below. Do not mark remaining cases as passed on the basis of CI.

Use a supported Windows device, authorized network and official clients in a supported service region. Review the source and verify the build's SHA256SUMS.txt against the executable. CI artifacts are unsigned previews; keep Windows security features enabled. No credentials or raw CLI output should be submitted to a public issue.

Record Windows version, launcher source SHA, client versions, route type, and pass/fail for each case. Redact project paths, proxy names and account details. Do not share token or configuration contents.

| ID | Scenario | Required outcome |
|---|---|---|
| A01 | Clean start with no saved settings | No launch without a new check |
| A02 | Save, close and reopen | Preferences restored, verification invalid |
| A03 | Configured local proxy stopped | Check fails, actionable explanation, no alternate route |
| A04 | Same authorized proxy restarted | Fresh check can succeed; no global changes |
| A05 | Disconnect or change network during check | Stale result never enables launch |
| A06 | Sleep/resume and physical reboot | Prior success not reused; selected settings restored only |
| A07 | Official Codex CLI local auth and doctor | Accurate result, no model prompt until user initiates |
| A08 | User-authorized minimal Codex request | Official client succeeds without unrelated settings change |
| A09 | Official Claude Code and authorized minimal request | Correct auth and real client readiness assessed separately |
| A10 | Registered Codex Desktop activation | Activation distinguished from connectivity; manual scoped proxy not claimed |
| A11 | Cancel and close during checks | No orphan diagnostic process; existing sessions unaffected |
| A12 | Repeat 20 checks and starts | No uncontrolled accumulation or stale result |
| A13 | Windows 10/11, 100/125/150/200% DPI, keyboard navigation | Controls remain reachable and readable |
| A14 | Forget preferences | File deleted; no stored verification |
| A15 | Compare global proxy settings before and after | No launcher-initiated global mutation |
| A16 | Signature, installer and update review | Pending signed release infrastructure; not satisfied by checksum alone |

For A08/A09 use a benign prompt inside the official client's interface, after explicit user authorization and awareness of possible usage charges. Do not use CI secrets or share outputs containing personal information.

A failure must be logged, corrected and retested. A successful local test is evidence for that device and configuration, not a universal stability guarantee.

## Real-device retest, 2026-12-03

Build under test: source commit `22571d951cbb08592e0a8d1b128a6530ae32c248`, [CI run 47125051372](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47125051372). Executable identity was not independently rechecked in the retest evidence. Windows version not yet recorded. Official Codex CLI v0.172.0, System route with an HTTP proxy.

- The previous HTTPS transport failure was not reproduced in the retest: launcher reported HTTP 200 from chatgpt.com and HTTP 302 from auth.openai.com, curl exit 0 for each.
- A07: PASS for this observed run. Local auth status and Codex Doctor HTTP/WebSocket checks reported success. One-click launch started an interactive official Codex session.
- A08: BLOCKED by the official client's usage limit response. The client received a quota response after a user-initiated prompt; successful model output remains unverified. Do not treat this as a transport failure or attempt quota circumvention.
- A10: PARTIAL. The registered Desktop package was discovered; actual activation and Desktop connection have not yet been tested in this retest.
- A13: PARTIAL. Dark workspace rendered on a real device; title bar, dropdown arrows and disabled-control contrast require further visual work. DPI, light theme and keyboard matrix remain untested.
- Other cases remain pending or only have CI evidence. No stable release or account-safety guarantee.

Only sanitized observations are recorded here. No user paths, account identifiers, screenshots, proxy address, raw client logs or credentials are included.

## Device observation: 2.4.3, 2026-12-03

User reported matching expected EXE hash, 64-bit Windows build 28000, Codex CLI and Desktop registration present, Claude CLI absent from PATH and the native user-bin location. Authenticode status NotSigned. The downloaded readiness PowerShell script was blocked by the local execution policy; no policy changes requested. The official WinGet package discovery succeeded, but the official Claude executable download returned HTTP 403; install did not complete. Cause is unknown; no alternate source, retry or route change is attempted. These observations do not establish successful Claude service access or Desktop activation. In 2.4.4 the GUI Device readiness command replaces the need to run the unsigned readiness script for everyday local inventory. It reports a calculated hash, not independent authenticity, and no account data. Desktop inventory still uses a fixed local Windows PowerShell command, not a downloaded script. Store signing and live service acceptance remain pending.

## Real-device observation: 2.4.9
Two screenshots showed Persian RTL content rendering, but CLI discovery stopped before network tests. Prior CLI inventory does not establish current installation or PATH visibility; cause remains unconfirmed. Disabled controls had dark text on accent surfaces, native light scrollbars/arrow and progress track conflicted with dark theme. In 2.4.10: merge current and saved user/machine PATH plus standard npm user bin without global changes; same search path is applied only to client child processes. Desktop activation is explicitly separate from CLI readiness, for system/direct modes only; registration discovery and user confirmation, no claimed connection or login verification. Custom button/progress and closed combo arrow rendering, compact spacing and RichTextBox log reduce visual defects. Native scrollbars can still follow Windows theme; actual screenshot retest and accessibility validation pending. No private screenshot paths or account information recorded.


## Real-device observation: 2.4.14, 2026-12-03

- Device showed correct preview version, brand mark in title/sidebar, System route with explicit configured HTTP proxy, HTTP 200 for both public probes, local CLI auth and official Doctor HTTP/WebSocket success. CLI process creation was requested.
- User reported receiving a model response, then reported an unexpected interruption. The screenshot of a reply does not independently identify the replying client. Treat this as positive but non-durable user-reported model access; A08 remains partial. Exact cause of interruption, client error, elapsed time and process lifetime remain unknown.
- Source audit: the 120-second readiness lease and network/power notifications invalidate permission for a new launch; they do not terminate independent interactive processes. 2.4.15 separates latest CLI process observation from readiness, captures exit status on the original process handle, cancels observation without killing the child, and records sanitized network/power events. A live process is not evidence of a live model connection. No automatic session restart or route change.
- Taskbar icon ownership not confirmed. Native window icons are explicitly set and checked in smoke test; white native scrollbar and full DPI/accessibility/visual acceptance still require attention.
- Retest on unchanged authorized route: observe an active official session beyond the readiness lease, verify the launcher distinguishes expiry from process exit, record sanitized client error and time if model transport fails, verify existing session survives launcher closure, test repeated requests and cancellation. Do not intentionally break the user's working installation or network. Test recovery in isolated fixtures.
