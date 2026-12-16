# OpenBot Desktop — development branch

Use the official Windows installer. The default is the per-user installation. Settings > Connection > OpenBot > Advanced settings can select another local signed executable. VDL validates Authenticode, publisher name and the OpenBot product metadata. Unsigned and redirected executables are rejected.

**Home > OpenBot** shows Connect and Open. Open runs a fresh local preflight without requiring Connect first. Connection diagnostics has a separate public OpenRouter catalog probe. No catalog result proves account or model access, and this optional test never gates opening OpenBot.

**OpenBot-only proxy** is under Settings > Connection > OpenBot > Advanced settings. Save it independently of Codex and Claude preferences. VDL rejects an unavailable or mixed System route rather than silently going direct, and does not change Windows networking or relaunch other tools.

For on-device acceptance use one authorized model and record a real response after fresh VDL launch, explicit quit/relaunch, and OpenBot's own Restart. Compare with the known PowerShell control. Record the engine, version, route type and failed stage, not credentials or chat data. Keep existing Codex and Claude sessions open and confirm they stay connected and their preferences do not change.

## Windows acceptance (manual, not yet certified)

- In both themes, Persian RTL and English, switch all three cards at 100%, 125% and 150% DPI. Check Home and Connection, keyboard focus, saved selection and CLI session preservation.
- Missing executable, untrusted signature or already-running app: no launch. Fully quit OpenBot including the notification area before applying a new route. VDL never stops an existing OpenBot.
- Let prior verification expire and use Open directly. Confirm a new preflight is required, and that moving into or out of the OpenBot views does not interfere with other clients. Stop the chosen local listener before the fresh preflight; expect no launch and no silent fallback.
- Confirm optional catalog failure is visible in Connection diagnostics but does not gate a later explicit Open. Model readiness must be judged by a real response in OpenBot itself, not by a running process, local preflight or public catalog.
- Only the user can confirm a live agent response from within OpenBot using their own authorized service. Never attach raw logs, keys, private paths or account information to an issue.
