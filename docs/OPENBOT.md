# OpenBot Desktop — development branch

Use the official [Windows installer](https://openbot.run/download) and default per-user installation. Only the standard Programs/OpenBot/OpenBot.exe under LocalApplicationData is considered. VDL checks Windows Authenticode validation and the expected publisher name (not a certificate pin); nonstandard, unsigned and redirected installations are unsupported. This checks the launcher executable, not every application resource.

**Home → OpenBot → Connect → Open**. No project, account, API key, login test or model request is required. The selection is saved only with Save preferences. The optional public OpenRouter catalog HTTPS check is off on startup and never tests inference or sign-in. Without it a successful check means local installation and route preflight only. OpenBot owns provider configuration and authentication.

**Settings → Connection** selects System, Manual HTTP proxy or Direct for subsequent starts. The OpenBot process gets its own environment; loopback stays local. System resolves the Windows policy for openbot.run and, when selected, the OpenRouter catalog. A mixed result is rejected. This is a snapshot, not a PAC implementation for arbitrary agent endpoints. Only clients that honor proxy environment variables use that route. No Windows proxy rewrite or automatic fallback. The Codex and Claude desktop launch paths are unchanged.

## Windows acceptance (manual, not yet certified)

- In both themes, Persian RTL and English, switch all three cards at 100%, 125% and 150% DPI. Check Home and Connection, keyboard focus, saved selection and CLI session preservation.
- Missing executable, untrusted signature or already-running app: no launch. Fully quit OpenBot including the notification area before applying a new route. VDL never stops an existing OpenBot.
- Check a configured route; change route, suspend, cancel or wait two minutes. Confirm that Open is disabled until a fresh check. Stop the selected local listener between check and launch; verify no fallback and no launch.
- With the optional HTTPS check enabled confirm a denied response is not reported as connected. On success, Open rechecks the publisher, route and optional public endpoint before starting. Confirm one app opens, local services work, and launching or exiting VDL leaves other clients unaffected.
- Only the user can confirm a live agent response from within OpenBot using their own authorized service. Never attach raw logs, keys, private paths or account information to an issue.
