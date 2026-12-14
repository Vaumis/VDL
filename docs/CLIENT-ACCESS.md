# Client discovery and access boundaries

The user-device report showed a missing Claude CLI before any network probe. The launcher checks the current PATH and the documented native Windows user bin for Claude. Missing files are reported without contacting a provider. The launcher does not install clients automatically. A file being found does not authenticate its publisher. See https://support.claude.com/en/articles/14554922-claude-code-user-faq and https://code.claude.com/docs/en/cli-reference for official installation and auth status documentation.

HTTP 403 is an access denial of unknown cause; it is not evidence of nationality, location, or a suspended account. HTTP 429 is an endpoint rate limit, not necessarily a model quota. HTTP 451 is an access restriction. These responses stop the launcher check without automatic retry, identity changes, alternate routes or bypass attempts. A successful local authentication check does not imply account entitlement. No provider secrets or model prompts are used in automated tests.

Use the official clients only where authorized, and respect applicable provider access policies:
- https://help.openai.com/en/articles/7947663-chatgpt-and-openai-api-supported-countries-and-territories
- https://www.anthropic.com/legal/supported-regions

For users without access to a hosted service, a future independent local-model workspace may offer offline development without connecting to restricted providers. This is a separate potential feature, not currently implemented.

2.4.2 preview: official client setup links are available from the UI; the launcher never runs an installer. Claude auth status is parsed conservatively using documented JSON authMethod values and exit codes. Missing, invalid, timed-out, truncated, contradictory or unknown status does not authorize a one-click launch. Raw account fields are not shown or persisted by the launcher. No real Claude installation or authenticated service test has been performed. The official command is documented at https://code.claude.com/docs/en/cli-reference .

## Managed CLI lifecycle (Windows)

Normal launcher sessions use launcher-owned Windows Job Objects for Codex CLI and Claude CLI. The launcher tracks only process trees it created; it does not search for or terminate unrelated processes by executable name or PID. Each provider has an independent Disconnect action. Disconnect requests termination only after explicit user confirmation. Closing the launcher closes its owned job handles, which applies the configured kill-on-job-close policy to those owned process trees. A failed readiness refresh does not terminate an interactive CLI process.

Set `VAUMIS_MANAGED_CLI_PREVIEW=0` only as a temporary compatibility opt-out. Offline tests can explicitly override the setting without enabling live provider traffic.

CLI readiness checks are bounded, read-only local commands plus HTTPS probes. They do not send prompts or verify a running model conversation. Codex and Claude readiness can expire or become unconfirmed while an existing CLI process remains alive. The launcher must report these as separate facts.

Claude CLI can be opened after executable startup and route checks even when local authentication is not yet configured, so the user can complete sign-in in the official CLI. This does not claim that a subscription, entitlement or model request is available.

## Claude Desktop

Claude Desktop is a separate graphical application. The launcher checks the exact registered package identity, supported signature type, package integrity and Windows network route before offering activation. A successful HTTPS probe is not proof of Claude Code access or an authenticated Desktop session. The Desktop app uses its own Windows network settings; manual CLI proxy settings are not applied to it. “Stop monitoring” stops launcher diagnostics only; it does not close or disconnect the official Desktop app.

## Installation and live validation

Claude CLI setup is user-initiated from the official setup action and may require Windows App Installer/WinGet agreements and network access. Cancelling setup is not a successful installation. Re-run local discovery and `claude --version` after setup. Never paste API keys, OAuth tokens, raw auth output or account files into diagnostics.

Offline Windows CI validates compilation, process ownership fixtures, route/session guards, localization, UI rendering and packaging structure. It cannot certify live provider access, account eligibility, a real signed Claude Desktop package on a target machine, or long-running user sessions. Those require explicit Windows acceptance testing.


## December 4 live-device findings and follow-up

The latest user-device report spans 11:37:20–12:21:52 (about 44 minutes). Codex CLI HTTPS and official Doctor HTTP/WebSocket checks passed repeatedly during that window, including after the interactive CLI root exited at 11:53:10. Those later checks do not prove that the original model session survived or restarted. Codex Desktop's bundled-engine probe is separate from the running GUI session; its final check at 12:21:52 reported HTTP failure while WebSocket remained successful, with the cause unclassified.

An earlier device run returned Claude Desktop integrity-probe exit 97. The latest final report now shows registration probe exit 0, integrity probe exit 0, and a supported Desktop registration. The revised check selects exactly one `Claude.exe` entry among manifest applications, keeps package-root containment, Anthropic Authenticode signer, publisher equality, Windows package identity and content-integrity checks, and binds the returned Start menu ID to that manifest entry. This latest success confirms local registration and package integrity only; it does not verify Desktop activation, network session, account or model access. Exit 97/99 retains a sanitized explanation. Unknown or ambiguous identities remain blocked; no trust check is bypassed.

Claude Code was not discovered, so no provider network check occurred. No valid existing official npm package metadata was present, so automatic repair was unavailable. The final device report also records `Installed CLI path selected (publisher not verified)` for Codex. The current path guard validates a local path and executable name, not publisher identity or official package provenance. This is a known trust limitation; do not describe the selected executable as publisher-verified. Stable release requires provenance verification for supported official install forms, with unknown clients visibly untrusted and a deliberate manual-troubleshooting path.

The final device report shows two explicit WinGet attempts ending immediately with `-1978335230` / `0x8A150002`. Microsoft defines this as `APPINSTALLER_CLI_ERROR_INVALID_CL_ARGUMENTS` (invalid command-line arguments), not cancellation (`0x8A150005`) or download failure (`0x8A150008`). Do not conflate this final result with the separate earlier run that was cancelled during download. The exact rejected argument is not yet known because the supplied report does not include the installed App Installer version or the local verbose parser log.

The launcher uses the official `Anthropic.ClaudeCode` package, user scope, explicit agreements, verbose logging, and the selected Windows route via `--proxy` or `--no-proxy`; mixed routes are refused rather than silently bypassed. The current report-driven change records a sanitized WinGet version and the validated option names while redacting the proxy value. Windows App Installer writes verbose logs locally under:

`%LOCALAPPDATA%\Packages\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe\LocalState\DiagOutputDir`

Do not paste raw logs: they may contain local paths, source URLs or machine-specific details. Inspect the local verbose log and recorded App Installer version before another attempt. The launcher must verify local discovery and `claude --version` after the installer exits; a download-stage message is never proof of installation.

Microsoft documents the WinGet return codes, install arguments, proxy options and verbose log location in its official documentation. These are installation/diagnostic paths, not proof of account or model access.


## Managed CLI root-exit diagnosis

The launcher observes the original CLI root process handle separately from Windows Job Object accounting. A root exit does not prove that the entire owned process tree has ended. When the root exits, diagnostics record its exit code, the number of still-running roots, active owned job trees, active owned processes, and whether an explicit Disconnect was pending. A Windows console-control exit (`0xC000013A`) does not identify who initiated the event.

Natural root exit never triggers an automatic restart or termination. Remaining descendants stay tracked in their owned job until they exit naturally or the user explicitly confirms Disconnect. Completed jobs are reaped only after job accounting reports zero active processes. Readiness expiry is separate from process lifetime and must not terminate an interactive CLI session.

The offline process-lifecycle tests start synthetic owned roots that exit while a child remains alive. They verify that the child stays in the owned job, that the exact observed Windows console-control status `0xC000013A` is classified without guessing its initiator, and that each job is reaped only after the child exits naturally. This does not certify the behavior of a live Codex account or a long-running provider session; those still require target-device acceptance.


## Claude Code API and web sign-in endpoints

The Claude Code CLI check treats `api.anthropic.com` as the required model-API host and `claude.ai` as a separate web sign-in surface. A root-path HTTP 404 from `api.anthropic.com` proves only that the origin returned an HTTP response; it does not prove that an authenticated API request or model request will succeed. HTTP 401 likewise establishes reachability, not authentication or entitlement.

An origin HTTP 403 from `claude.ai` is advisory for the CLI only after the `api.anthropic.com` probe succeeded, curl completed successfully, and any proxy CONNECT was accepted. In that narrow case, the launcher keeps the website warning separate, permits only an explicit user-confirmed launch of the official CLI for manual troubleshooting, and continues to report account and model access as unverified. It does not retry the denial, change routes, bypass provider controls or claim a successful session. The Home status and Desktop diagnostic status display the exact `claude.ai` HTTP 403/API-host-response distinction; those messages are localized for all 16 supported UI languages and do not imply API or model access.

The read-only Claude Desktop network check uses the same distinction for its status display: an API-host response followed by a `claude.ai` origin 403 becomes a warning, while Desktop session and model access remain unverified. Desktop activation remains a separate explicit user action.

A 403 from `api.anthropic.com`, proxy-side denial (including HTTP 407), TLS failures, transport timeouts, HTTP 429 rate limits and HTTP 451 access restrictions remain blocking. The periodic Claude readiness refresh applies the same distinction and never restarts or terminates an existing CLI process.

## December 4 Claude endpoint observation

The final device report returned origin HTTP 404 from `api.anthropic.com` and origin HTTP 403 from `claude.ai`, with proxy CONNECT 200 for both. The 404 confirms only an HTTP response from the API host, not API functionality or model access. The 403 cause is unknown and is not proof of a geographic restriction. Claude CLI was not installed, so no CLI provider request was made. Claude Desktop registration and package integrity passed, but its authenticated session and model access remain unverified.
