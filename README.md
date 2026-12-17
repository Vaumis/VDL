# VDL — VAUMIS Dev Launcher

A Windows companion for the official **Codex** and **Claude Code** clients. It checks local installation and network readiness, then lets you open the selected official client yourself. It does not provide its own AI service, subscription, or credentials. This MIT-licensed project is independent of OpenAI and Anthropic.

> **Development preview.** Public previews are unsigned. A stable public installer is not available until publisher signing and live device acceptance pass. See [Releases](https://github.com/Vaumis/VDL/releases) and the [release gates](docs/RELEASE-GATE.md).

## Download

- [Public preview releases](https://github.com/Vaumis/VDL/releases): download the versioned ZIP under **Assets**, not an automatically generated source archive.
- Latest verified public preview: [2.4.50](https://github.com/Vaumis/VDL/releases/tag/v2.4.50-preview) · [VDL-2.4.50.zip](https://github.com/Vaumis/VDL/releases/download/v2.4.50-preview/VDL-2.4.50.zip) · [successful validation and publication](https://github.com/Vaumis/VDL/actions/runs/49300588020).
- Verify both package and executable hashes using the release notes; checksums do not authenticate the publisher. Never disable Windows security protections.

## Quick start

1. Install the applicable official client and sign in there. The launcher does not supply an account.
2. In **Home**, choose your project folder and select Codex or Claude.
3. Select **Connect** for Terminal or Desktop. You can queue the other checks without opening a client.
4. Select **Open** only after the check passes. The launcher never submits a model prompt.
5. If necessary, check **Settings → Connection**. Desktop clients use their own Windows network configuration and do not inherit the launcher's manual CLI proxy.

## OpenBot Desktop (source branch only)

Select **OpenBot** in Home. Use **Check connection** to verify the local client and selected route, or **Open** to perform a fresh preflight and open the app. The public OpenRouter catalog probe is separate, under **Connection**; it does not check account or model access or block opening the app. OpenBot-only proxy and executable selection are under **Settings → Connection → OpenBot → Advanced settings**. The Home status states when OpenBot is running separately from any diagnostic result. VDL does not restart an existing OpenBot or change its current route. These updates are not in the published 2.4.50 archive. [Scope and Windows acceptance](docs/OPENBOT.md).

## What the indicators mean

| Result | What it confirms |
| --- | --- |
| Installed | The launcher found a local client. |
| Sign-in unconfirmed | The launcher did not verify a local sign-in to the applicable account. |
| Network checks passed | The selected checks succeeded. A live model session is not verified. |
| HTTP 403 | The web endpoint denied the probe. This does not establish why it denied access, your plan, or your location. |

Claude web chat and Claude Code are separate. A Free chat login does not unlock Claude Code. The launcher's Claude CLI path uses an eligible official Claude account; it does not pass inherited alternate API addresses and credentials to that CLI process. That does not alter Windows settings, existing clients or saved credentials. See [Claude Code account requirements](https://support.claude.com/en/articles/11145838-use-claude-code-with-your-pro-max-or-ultra-plan).

**Privacy and safety.** Network checks do not send prompts. Local auth and diagnostic output is classified rather than copying raw account output to the UI. The launcher does not change the system proxy, fall back to a direct connection when a previously selected proxy goes away, bypass TLS verification, or confirm a subscription based on HTTP results. In System mode, recovery can revalidate a loopback proxy newly selected by Windows. No running client is restarted, and launch authorization still requires a fresh successful check. Review a local report before sharing it. No automatic unsigned executable install or update.

**Build from source.** On Windows, use `Build-Once.cmd` for the graphical builder, or run `powershell.exe -NoProfile -File .\scripts\Build-Launcher.ps1 -Headless`. Build requirements: Windows PowerShell, the 64-bit .NET Framework compiler, and Python. Verified preview output goes to `dist/` only after the offline suite passes. A matching checksum does not authenticate the publisher.

[Architecture](docs/ARCHITECTURE.md) · [Daily use](docs/DAILY-USE.md) · [Security](SECURITY.md) · [License](LICENSE)

## راهنمای فارسی

برای دریافت نسخه آزمایشی، [صفحه انتشارها](https://github.com/Vaumis/VDL/releases) را باز کنید و فایل ZIP نسخه را از بخش Assets بگیرید؛ فایل‌های Source code بسته اجرایی نیستند. هش ZIP و فایل اجرایی را با مقادیر درج‌شده مقایسه کنید. تطابق هش جایگزین امضای ناشر نیست.

**VDL (لانچر توسعه VAUMIS)** برای بررسی و اجرای ابزارهای رسمی Codex و Claude Code در ویندوز است. خودش مدل، حساب یا اشتراک ارائه نمی‌دهد. پوشهٔ پروژه را در «خانه» انتخاب کنید، برای ابزار موردنظر «اتصال» را بزنید و فقط پس از تأیید بررسی‌ها «اجرای ابزار» را انتخاب کنید. بررسی‌ها به ترتیب صف اجرا می‌شوند و هیچ ابزار یا درخواست مدلی خودکار اجرا نمی‌شود.

«بررسی شبکه موفق» به معنی دسترسی قطعی به حساب یا مدل نیست. خطای `403` به معنی ردشدن درخواست است و علت آن را مشخص نمی‌کند. ورود رایگان به وب‌سایت Claude هم دسترسی به Claude Code را فعال نمی‌کند. نسخهٔ آزمایشی فعلی امضای ناشر ندارد و نسخهٔ پایدار عمومی نیست.

برای OpenBot در «خانه»، گزینه «بررسی اتصال» مسیر و نصب محلی را بررسی می‌کند و «اجرای ابزار» خودش بررسی تازه‌ای انجام می‌دهد. آزمون فهرست OpenRouter در بخش «اتصال» جداست و نه دسترسی به مدل را تأیید می‌کند، نه جلوی باز شدن برنامه را می‌گیرد. پراکسی و فایل اجرایی OpenBot در «تنظیمات ← اتصال ← OpenBot ← تنظیمات پیشرفته» قرار دارند. این اصلاحات در فایل منتشرشده ۲٫۴٫۵۰ نیستند.

## Historical previews

## 2.4.0 preview
Includes a dedicated proposed Launch Mark vector icon and in-app stable release discovery. Download/staging is disabled until a trusted publisher identity is enrolled. [Update design](docs/IN-APP-UPDATES.md) · [Brand and signing](docs/BRAND-AND-SIGNING.md). No public Authenticode signature or stable release yet.

## 2.4.1 preview
The owner accepted the independent launcher mark. Persistent shortcut activation and rollback on process-start failure are implemented and tested with synthetic files. Trusted publisher enrollment is still required; no signed update or stable release is claimed. [Latest verified CI](https://github.com/Vaumis/VDL/actions/runs/47130303225).

## 2.4.2 preview
Native Claude Code discovery and conservative local authentication classification, official setup links and explicit access-denial diagnostics. [Verified Windows CI](https://github.com/Vaumis/VDL/actions/runs/47132125152). Real Claude account access, actual signed update and production signing remain release blockers.

## 2.4.3 preview
[Verified Windows build](https://github.com/Vaumis/VDL/actions/runs/47133044316): 199 offline/installation assertions, local readiness report, and unsigned MSIX packaging proof. See [Store packaging and device acceptance](docs/STORE-AND-DEVICE-ACCEPTANCE.md). Synthetic-identity MSIX is not installable production distribution. Store registration and certification, signed standalone updates, and live device acceptance remain pending.

## 2.4.4 preview
Use **Device readiness** in the sidebar to inspect local tool presence and copy a sanitized report without running a downloaded PowerShell script. [Verified Windows build](https://github.com/Vaumis/VDL/actions/runs/47142758067): 211 assertions. Actual Claude/desktop service access and public signing remain unverified.

## 2.4.5 preview
Six-page workspace, simpler primary actions, independent client inventory, collapsible advanced settings and automatic release metadata checks. Update is enabled only for a fresh candidate with enrolled publisher trust; install requires additional integrity and signature verification. [Verified Windows build](https://github.com/Vaumis/VDL/actions/runs/47144875706): 224 assertions. [Workspace and update UX](docs/WORKSPACE-2.4.5.md). No production signature or actual signed update yet.

## 2.4.6 preview
Updates, appearance, language, automatic release checks, and diagnostics are consolidated in Settings. English, Persian RTL content, and German UI text, with explicit preference saving and backward compatibility. [Verified Windows CI](https://github.com/Vaumis/VDL/actions/runs/47145736655): 238 assertions. [Settings and localization](docs/SETTINGS-LOCALIZATION.md). Technical diagnostics and external client text retain original language; no signed update or certified release yet.

## 2.4.9 handoff
16 language choices, consolidated settings, graphical preview installation and state-dependent unsigned preview notices. [Current preview index](docs/preview-channel.json), [handoff and acceptance](docs/HANDOFF-2.4.9.md), [CI](https://github.com/Vaumis/VDL/actions/runs/47150520297). No automatic unsigned executable installation.
