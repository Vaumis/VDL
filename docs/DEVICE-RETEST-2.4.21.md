# 2.4.21 device retest gate

Candidate runtime source: ddd23e2aa66d670f067e947ced4cd0360b7ea119; Windows build 47197752330. This documentation commit does not alter runtime code.

## Confirmed device evidence from 2.4.20
- Codex CLI executable, version, local authentication, both public HTTPS probes (origin and CONNECT 200), and Doctor HTTP/WebSocket passed. Explicit launch succeeded. Owner confirmed they intentionally closed the console. Exit 0xC000013A is not a network failure. Keep the existing route and do not reinstall a working CLI.
- Owner reports Desktop does not connect even though registered application activation succeeds. Desktop registration is not authenticated model access. The exact cause is still unknown.
- Claude executable was not discovered and no valid existing official npm metadata was found; network was not tested. Missing installation is distinct from a broken installation.

## 2.4.21 changes and limitations
- Desktop check performs registration, configured Windows proxy listener and HTTPS evidence with a single bounded same-route transient retry. Neither HTTPS nor activation confirms Desktop account/session readiness. Do not promise Desktop proxy inheritance or modify OS security settings.
- Missing Claude exposes explicit official WinGet installation (Anthropic.ClaudeCode, user scope, exact package, no force/hash override), with agreement confirmation, five-minute bound, cancellation, sanitized exit reporting, and post-install discovery/check. System mode only. No alternative source after denial. Actual App Installer alias, provider download and install have not yet been exercised on owner's device; previous official download returned 403.
- Background diagnostics use contained processes without a console window; stages and periodic elapsed-time heartbeat are visible in Connection. Heartbeat is liveness, not download percentage or proof of repair progress. No raw credentials or unfiltered output.
- Existing isolated npm repair remains opt-in and limited to recognized package/version; no claim of general automatic repair.
- Source/fixture tests are not live service tests. No stable publication or signing claim.

## Acceptance order
1. Keep known-working Codex CLI route. Recheck and open independently; verify normal model response only if desired.
2. Select Codex Desktop check; inspect named Windows network stage and results. Then explicitly open Desktop and verify a normal response in its own UI. If still failing, retain sanitized log and actual Desktop error text, not account/session secrets.
3. Select Claude and check. If missing, approve official installation only if wanted and eligible; observe Connection log. A successful installer must be followed by verified discovery/version/authentication/network. Account login remains in the official client.
4. Verify cancellation, responsiveness and distinct colors/labels; no automatic opening after check.
5. Verify real-device latency, icon, DPI and soak before production acceptance.
