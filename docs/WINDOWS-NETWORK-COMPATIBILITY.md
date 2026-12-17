# Network compatibility is a release gate

VDL must not depend on a VPN brand, executable name, or port number. On supported Windows and official client versions, use the route the owner chose. A route change invalidates old launch readiness; no prior green state authorizes a different route and no existing client is restarted.

| Configuration | Acceptance behavior |
|---|---|
| System VPN/tunnel or ordinary OS-routed connection | Use the Windows route; diagnose reachability without claiming that the traffic is inside a VPN. |
| Windows-selected uniform HTTP proxy | Check the selected route. A different loopback port must pass fresh transport and client-specific checks before readiness changes. |
| User-selected HTTP proxy | Honor only that address, including an independently configured OpenBot route. If it disappears, wait or request a new configuration; never silently substitute another route. |
| PAC, mixed proxy/direct, unsupported proxy protocol or credentials | Honor one uniform representable Windows result. Otherwise keep launch locked, report the reason and allow a fresh check when configuration is supported. Never guess a proxy or bypass it. |

Before an official compatibility claim, run native checks on clean Windows 10 and 11 environments where the individual upstream client is supported. For the cards being claimed, start with a successful route, test an outage longer than the short retry sequence, restore that route, and verify recovery without an Open action. Repeat with proxy port rotation and a second independent VPN client. Separately test a system-tunnel route and a blocked/missing route. Confirm that existing sessions are not restarted, manual cancellation is respected, and no card reports model access based on a public HTTPS response. A successful test on one Windows machine or VPN does not establish compatibility on a different one.
