# Reliability and release acceptance contract

Status: draft implementation and test gate; not stable-release approval.

## Invariants
- Keep launch-readiness lease, latest observed CLI process state, and actual provider/model access distinct. Never infer live model access from process lifetime or a public HEAD probe.
- Network or power changes invalidate new-launch readiness, not user sessions. Use cancellation only on launcher-owned diagnostic operations and observation handles. Interactive sessions are never killed or automatically restarted. A new observation replaces the old one without terminating either session.
- Retain the selected route. Recheck it before launch and before retry. Never change OS proxy settings, select alternate routes automatically, disable TLS, or retry explicit access denials/rate limits. Only one same-route recheck for classified curl timeout/receive failure with a complete marker and no origin response or proxy rejection.
- Require positive, unambiguous official Doctor WebSocket and HTTP lines; reject missing, duplicated or inconsistent output. Local credentials do not establish account eligibility or model success.
- Repair only after explicit persistent consent; exact existing package version, bounded isolated staging, official registry only when the selected mode permits it, no lifecycle scripts, no elevation. Verify recovered copy before using it. Preserve original installation and account data. Never retry endlessly or silently switch tools.
- Keep report data sanitized; do not copy raw credential output. Human approval remains required for new credentials, new installation, security-sensitive changes and unsigned downloads.
- A checksum is not a publisher signature. Windows signing remains deferred by user decision. Unsigned builds remain visibly previews; do not auto-install or claim signed production trust.

## Release gate (all applicable evidence required)
1. Exact source commit and artifact hash, clean Windows build, all unit/integration/UI smoke tests green; verify offline test output and no hidden modal error/hang. Review actual render artifacts.
2. Regression: invalid manual proxy blocks actions; valid route succeeds; explicit denial does not retry; temporary transport retry bounded and cancelled correctly; route changes abort new launch; 120-second lease expiry leaves existing session intact.
3. Process regression: native and npm shim launch, delayed exit, nonzero exit, closing launcher and observation cancellation leave other sessions intact. Verify taskbar icon ownership separately for launcher and console.
4. Isolated repair fixtures: missing shim, missing platform package, corrupted staging, offline cache miss, cancellation and concurrent instances. Confirm no original package/account changes. Claude repair adapter remains incomplete.
5. Authorized real-device soak: at least 60 minutes of normal interactive use, repeated benign user-authorized requests, note timestamps and sanitized error class; no forced model traffic, no intentional network disruption. Recheck after natural interruptions. Test both official clients separately. The observed 2.4.14 model reply followed by sudden interruption is not a soak pass.
6. Visual acceptance: dark/light, Persian/English, DPI 100/125/150/200%, minimum window size, long translations, keyboard-only and high contrast. No clipped primary controls; native scrollbar and ambiguous taskbar icon remain open issues.
7. Update/rollback: signed path only if trust enrolled; otherwise explicit unsigned preview download, independently verified hash, preserve previous executable and managed shortcut. Do not update the public preview index before verifying the exact candidate artifact. Codex publication role follows user approval; do not merge overlapping changes blindly.

Record pass, fail, partial or blocked per case. No unconditional uptime promise: provider outages, quota, network and account restrictions are external. Release decision requires evidence, not merely a successful short connection.
