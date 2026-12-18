# Network compatibility is a release gate

VDL must not depend on a VPN brand, executable name, or port number. On supported Windows and official client versions, use the route the owner chose. A route change invalidates old launch readiness; no prior green state authorizes a different route and no existing client is restarted.

| Configuration | Acceptance behavior |
|---|---|
| System VPN/tunnel or ordinary OS-routed connection | Use the Windows route; diagnose reachability without claiming that the traffic is inside a VPN. |
| Windows-selected uniform HTTP proxy | Check the selected route. A different loopback port must pass fresh transport and client-specific checks before readiness changes. |
| User-selected HTTP proxy | Honor only that address, including an independently configured OpenBot route. If it disappears, wait or request a new configuration; never silently substitute another route. |
| PAC, mixed proxy/direct, unsupported proxy protocol or credentials | Honor one uniform representable Windows result. Otherwise keep launch locked, report the reason and allow a fresh check when configuration is supported. Never guess a proxy or bypass it. |

Before an official compatibility claim, run native checks on clean Windows 10 and 11 environments where the individual upstream client is supported. For the cards being claimed, start with a successful route, test an outage longer than the short retry sequence, restore that route, and verify recovery without an Open action. Repeat with proxy port rotation and a second independent VPN client. Separately test a system-tunnel route and a blocked/missing route. Confirm that existing sessions are not restarted, manual cancellation is respected, and no card reports model access based on a public HTTPS response. A successful test on one Windows machine or VPN does not establish compatibility on a different one.

## Live verification worksheet

Record the build commit and artifact SHA-256, Windows edition/build, client versions, and the route mode used for each card. Keep results separate for Codex CLI, Codex Desktop, Claude CLI, Claude Desktop and OpenBot. Use aliases for VPNs and routes in public records; never include addresses, credentials or raw session logs.

| Run | Setup and action | Pass criteria |
|---|---|---|
| Baseline | Open a supported Windows 10 and Windows 11 test session. Record each card's actual route and run its check. | Report discovery, endpoint transport, provider diagnostics and account/model access separately. Do not equate public HTTPS with sign-in or model readiness. |
| Extended interruption | On an isolated test session, start from a confirmed route. Interrupt it until the short retry sequence is exhausted, then restore it without pressing Connect. | The app keeps checking, clears stale readiness during the interruption, and rechecks after return without restarting any client. Record outage start, route restoration and first fresh success per card. |
| Split routes | Select different supported routes for Windows and OpenBot. Interrupt only the Windows route. | OpenBot success never changes Codex or Claude status. Each card recovers only through its configured route and fresh evidence. |
| Route replacement | Repeat with an independently configured VPN or OS tunnel, and test a Windows-selected loopback port change. Include the same change while an explicit Check is in progress. | A queued check is not lost or duplicated. An ambiguous route requires a fresh explicit check; an unavailable proxy never silently becomes Direct. |
| Cancellation and resume | Cancel one pending check; leave another scheduled. Repeat after Windows sleep/resume. | The canceled card does not retry; eligible checks resume without launching, ending or replacing an existing session. |
| Signed delivery | Verify the publisher and checksum independently; exercise clean install, update and rollback with the same signed candidate. | Wrong publisher and integrity failures are rejected, and rollback restores the previous usable version without changing existing client accounts. |

For each row, record PASS, FAIL, BLOCKED or NOT RUN, plus the exact expected and observed behavior. Record account or provider restrictions as blockers, not as evidence of a launcher or VPN failure. Use no model credits unless the account owner authorizes that test. CI runs validate the application and preview installer in isolation; they do not fill in live rows.
