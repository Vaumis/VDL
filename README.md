# VAUMIS Dev Launcher

**Unified AI development launcher for Windows**

Independent MIT-licensed connectivity diagnostics and launcher for the installed official Codex and Claude Code clients. Not affiliated with OpenAI or Anthropic.

> **Current handoff: 2.4.9 unsigned preview.** 381 automated assertions passed. Signing is deferred; real-device acceptance is pending. [Download the tested ZIP](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297/artifacts/15748798950) (expires 2026-12-10) · [Build verification](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297) · [Installation and acceptance](docs/HANDOFF-2.4.9.md).

## Preview capabilities

- Windows Forms workspace with a left navigation rail, matte dark/light themes, high-contrast fallback, project selection and six diagnostic stages.
- Explicit Windows system proxy, manually configured HTTP proxy, or user-selected direct/OS-managed route. No automatic alternate route, no automatic changes to global proxy settings.
- Bounded HTTPS probes using Windows system curl, official local auth status checks, and Codex Doctor HTTP/WebSocket checks.
- Stale-verification invalidation on network/power/input changes and a short-lived launch gate.
- Absolute CLI path selection and explicit launch in an independent Windows console, with a scoped environment.
- Cancellation, creation-time Windows Job Object containment, explicit handle inheritance, and bounded diagnostic output; no unattended inference or persistent raw diagnostic logs.
- Optional normal activation of a supported registered Codex Desktop Store package, after an explicit system/OS route check and user confirmation. Manual scoped proxy inheritance is not supported.

An HTTP response or local auth status is not proof of subscription, VPN use or model readiness. Existing interactive sessions are not managed or terminated. Use authorized networks and supported service regions. No access-control evasion, identity masking, TLS bypass, or account-ban prevention.

- Optional local preferences (no secrets or persisted verification) and fresh-check daily CLI launch.
- Selected loopback proxy listener preflight and route re-resolution before verification completes.

## Build and tests

The pinned Windows Actions workflow builds the unsigned executable, runs independent offline test harnesses and exercises an offline application/UI smoke test. See [last tested source commit](https://github.com/Vaumis/vaumis-dev-launcher/commit/20f32de41f78fcb6388cf0dfa87463b4f23ff622) and [successful build](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297).

Download the development artifact from that run if you need to inspect it (GitHub login may be required; artifacts expire). This is not a signed release. Do not disable Windows security tools to run it. To compile locally, review the source and run `scripts/build.ps1` from an authorized PowerShell environment with the Microsoft .NET Framework compiler installed. Build output is in `dist/`.

## Release status

Codex Desktop/MSIX activation with verified network behavior, authenticated live requests, Claude model readiness, real GUI/DPI validation, restart/reconnect scenarios, security review, broader containment stress tests and signing remain release gates. SOCKS-only and divergent per-host PAC rules are not supported by this integration preview. See [integration notes](docs/INTEGRATION-PREVIEW.md).

[Architecture](docs/ARCHITECTURE.md) · [Release gates](docs/RELEASE-GATE.md) · [Security](SECURITY.md) · [Contributing](CONTRIBUTING.md) · [Upstream](docs/UPSTREAM.md)

## License

MIT for this repository's original code. Official clients retain their own licenses.

## Preview installation
Use Settings > Install preview in the verified standalone executable to install for the current user without running a downloaded PowerShell script. See [current handoff](docs/HANDOFF-2.4.9.md). In-app preview notices are manual browser downloads only; executable installation remains trust-gated. The checksum is not publisher authentication.

## 2.4.0 preview
Includes a dedicated proposed Launch Mark vector icon and in-app stable release discovery. Download/staging is disabled until a trusted publisher identity is enrolled. [Update design](docs/IN-APP-UPDATES.md) · [Brand and signing](docs/BRAND-AND-SIGNING.md). No public Authenticode signature or stable release yet.

## 2.4.1 preview
The owner accepted the independent launcher mark. Persistent shortcut activation and rollback on process-start failure are implemented and tested with synthetic files. Trusted publisher enrollment is still required; no signed update or stable release is claimed. [Latest verified CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47130303225).

## 2.4.2 preview
Native Claude Code discovery and conservative local authentication classification, official setup links and explicit access-denial diagnostics. [Verified Windows CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47132125152). Real Claude account access, actual signed update and production signing remain release blockers.

## 2.4.3 preview
[Verified Windows build](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47133044316): 199 offline/installation assertions, local readiness report, and unsigned MSIX packaging proof. See [Store packaging and device acceptance](docs/STORE-AND-DEVICE-ACCEPTANCE.md). Synthetic-identity MSIX is not installable production distribution. Store registration and certification, signed standalone updates, and live device acceptance remain pending.

## 2.4.4 preview
Use **Device readiness** in the sidebar to inspect local tool presence and copy a sanitized report without running a downloaded PowerShell script. [Verified Windows build](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47142758067): 211 assertions. Actual Claude/desktop service access and public signing remain unverified.

## 2.4.5 preview
Six-page workspace, simpler primary actions, independent client inventory, collapsible advanced settings and automatic release metadata checks. Update is enabled only for a fresh candidate with enrolled publisher trust; install requires additional integrity and signature verification. [Verified Windows build](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47144875706): 224 assertions. [Workspace and update UX](docs/WORKSPACE-2.4.5.md). No production signature or actual signed update yet.

## 2.4.6 preview
Updates, appearance, language, automatic release checks, and diagnostics are consolidated in Settings. English, Persian RTL content, and German UI text, with explicit preference saving and backward compatibility. [Verified Windows CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47145736655): 238 assertions. [Settings and localization](docs/SETTINGS-LOCALIZATION.md). Technical diagnostics and external client text retain original language; no signed update or certified release yet.

## 2.4.9 handoff
16 language choices, consolidated settings, graphical preview installation and state-dependent unsigned preview notices. [Current preview index](docs/preview-channel.json), [handoff and acceptance](docs/HANDOFF-2.4.9.md), [CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297). No automatic unsigned executable installation.
