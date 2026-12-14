# Verified build evidence

## 2026-12-03 integration preview

Source commit: `e30ff1fa5636fd9e767ddd462b0913ba243a48e4`

Windows CI run: [47117979572](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47117979572)

Observed in job 144294051316:
- Source inventory and selected forbidden-pattern checks passed.
- Route-session: 17 assertions passed.
- CLI-path: 17 assertions passed, including a real synthetic CMD shim.
- Route-profile: 16 assertions passed.
- Diagnostic-runner: 11 assertions passed, including process exit, bounded timeout, cancellation, output drain and conservative Codex network report classification.
- Windows application compilation, executable self-test, offline Dashboard control/theme smoke test and artifact upload succeeded.

Total harness assertions: 61. The executable self-test is additional; it is not a real display, accessibility or provider test.

Artifact ID: 15727219144 (unsigned-development-build). GitHub reports digest sha256:9c9877ee589604085a3a1c7a6a9e9776d082a22e3096ad88a4eafa965583a8dc and expiry 2026-12-10T13:39:43Z. This digest identifies the uploaded artifact archive, not the inner EXE. The archive contains SHA256SUMS.txt for the executable.

Not established: runtime behavior on an end-user device; live account/model access; VPN behavior; Desktop/MSIX activation; UI visual/DPI matrix; fully race-free process isolation; signing. No stable release or account-safety guarantee.

## 2026-12-03 native isolation and Desktop activation pass

Source commit: `35f36e2ece47ba6c555599559839f40884b55d52`. [Windows CI run 47119221585](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47119221585), job 144298414998.

Observed: 17 route-session, 17 CLI-path, 16 route-profile, 15 diagnostic-runner, and 16 Desktop activation assertions passed (81 total). Static checks, unsigned EXE compilation, offline application/UI self-test and artifact upload succeeded. Diagnostic tests exercise immediate exit, owned descendant termination, and bounded long-line output. Desktop tests validate registration parsing and launch policy; they do not activate a real installed app.

Artifact ID 15727511124; GitHub archive digest SHA-256 685e60b266ecfeaa35e1f8329abbbb171f16d6b0bfc49d1b00206b704d1341e9; expires 2026-12-10T13:46:39Z. No stable release. Actual Desktop network behavior, real provider tests, reboot, DPI and broader process containment stress tests remain required.

## 2026-12-03 daily-use and local proxy pass

Source commit: `00d5055361c2617193c93ec9dd10917952ceaf41`. [Windows CI run 47120243018](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47120243018), job 144302006828.

Observed 17 route-session, 17 CLI-path, 24 route-profile, 15 diagnostic-runner, 16 desktop-activation and 19 preferences/daily-launch assertions (108 total). The suite includes real loopback TCP open/closed checks, cancellation, route identity checks, settings round trip, atomic replacement and corruption rejection. Static inventory checks, EXE compilation, offline dashboard self-test and artifact upload succeeded.

Artifact ID 15727692578; archive SHA-256 8e9fc3e5acb4ef78955b23944dbda8468bf856a925a789c0d047ffdd67b68e8e; expiry 2026-12-10T13:52:22Z. Unsigned preview, not a stable release. Local proxy listener tests do not establish end-to-end HTTP proxy behavior. No live account/model, actual Desktop or physical reboot tests were performed. Settings are local plaintext/base64, not encrypted. PAC timing and changes after verification remain limitations.

## 2026-12-03 preview packaging and installation

Source commit `10e57ebec903c13841812836e9c7b497ffec6d0d`, [Windows CI run 47121259987](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47121259987), job 144305589786. Observed all 108 existing offline assertions plus 12 installation assertions (120 total). Compile, executable self-test, isolated install and installed self-test, reinstallation, shortcut replacement, mismatched source rejection, corrupted existing file rejection and synthetic side-by-side upgrade passed. Earlier build-script parse and shortcut replacement failures were corrected before this successful run.

Executable SHA-256: `cafb65aa07418897b6a64ee17012dc7ac2f75db63f7b89d53733cab3b802b426`.
Artifact 15730456166, archive SHA-256 `8dfe45b11c82cf40245fff551855d225e2ea69371488a85441b7ecee6b927270`, expires 2026-12-10T13:57:59Z. Archive and executable hashes differ. Unsigned preview only. No signed release, real provider tests, physical reboot, actual Desktop connectivity, final visual/DPI matrix or automatic updater verified.

## 2026-12-03 workspace and interactive console

Source commit `81cc56234825a84f6a0b3e229fb73866ec355783`, [Windows CI run 47122121238](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47122121238), job 144308603834. Observed 108 previous core assertions + 5 interactive-launch assertions + 12 isolated installation assertions = 125. Synthetic interactive child demonstrated a console, chosen working directory and child-scoped environment; redirected handles were rejected. Static check, EXE compilation, offline dashboard stage/control smoke test, installed self-test and artifact upload succeeded.

EXE SHA-256 `cb4f6532448a493dbf134eeb5cdff6b98d6c4c42af55ef7736bf801928a35601`. Artifact 15731116859, archive SHA-256 `603f570bdd5b43b283bde334cec8afaf5b9289e9940eb277081c51eec08fbdfa`, expires 2026-12-10T14:02:37Z. Unsigned preview. No visual inspection, physical DPI matrix, real provider tests or signed update verified.

## 2026-12-03 first device feedback and curl transport correction

Source commit `22571d951cbb08592e0a8d1b128a6530ae32c248`. [CI run 47125051372](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47125051372). All 125 previous assertions plus 18 Windows-curl assertions passed; full compilation, UI smoke test and isolated installation succeeded. Local synthetic CONNECT rejection exercised the system curl executable without a provider request. EXE SHA-256 `81b4a09ad459265e8d0eaf02ec55ff99f3ffb546d405e30ca09215f82d49e2af`. Artifact 15732755673; archive SHA-256 `20a21f33c7a03294a5ddf9c018c6a73e516ac03d232569dfa6b61d028dbb7622`, expiry 2026-12-10T14:18:21Z. The earlier preview launched on a real user device but failed the HTTPS preflight; independent curl check succeeded. Root cause in HttpWebRequest remains unconfirmed. Updated preview has not yet been retested on that device. Unsigned; live account and Desktop tests remain pending.

Real-device retest: the curl-based HTTPS correction succeeded on the observed Windows device; Codex CLI local authentication, Doctor HTTP/WebSocket checks and interactive startup succeeded. Model output remains blocked by the official client's usage limit. See [device acceptance](DEVICE-ACCEPTANCE.md). No new CI count is claimed for this documentation change.

## 2026-12-03 version 2.4.0 preview: release checks, icon and signing gate

Source commit `a0e020008b8f4781a37b91ba60d7766f907f9d9a`. [CI run 47128197312](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47128197312). 143 previous assertions and 18 release-update assertions passed (161 total). Nine-resolution ICO generated and embedded; product/version resources and associated-icon extraction verified; unsigned binary rejected by Authenticode publication gate. EXE self-test and isolated installation succeeded. No real signed update, certificate enrollment, persistent upgrade activation or live GitHub release check verified. The provisional icon is not the approved VA master geometry. Prior real-device CLI connectivity evidence applies to the earlier tested build; this preview requires device retest.

EXE SHA-256 `791ac8de2da4a2ebaa3c304669cca072cc6fac72efb1b4bd5b68f97d1dd3044b`. Artifact 15733592101, archive SHA-256 `4a253791d9c09cf007f0842775a0730ab9302dfe3b87954576f4a21d53d3ad5e`, expires 2026-12-10T14:34:50Z. Unsigned development preview.

## 2026-12-03 version 2.4.1 preview: approved brand and persistent activation

Source commit `4fbbb790fafed176e094e8010e45dae28d906c39`. [CI run 47130303225](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47130303225). All 161 earlier assertions plus 9 update-activation assertions succeeded (170 total). Real temporary Windows shortcuts were created, switched and restored after a simulated start failure; unrelated shortcuts were preserved. Synthetic payloads were never executed. EXE compilation, nine icon resolutions, embedded icon check, unsigned publication rejection, UI self-test and isolated installation succeeded. Owner accepted the dedicated independent mark. Actual installed update, signed publisher verification, post-start health rollback and full device acceptance remain unverified. Earlier live CLI network success applies only to the tested earlier build. GitHub latest stable release endpoint returned 404; no stable release exists.

EXE SHA-256 `972803379d1477201669057445b198f9be0b8f76db31c54c83cf66ba34b9031f`. Artifact 15734753503, archive SHA-256 `0d39f6d716f859979fe0495473ef6dfe41f434889b9f58e3365997f5932aa2f0`; expires 2026-12-10T14:45:45Z. Unsigned preview only.

## 2026-12-03 version 2.4.2 preview: client discovery and auth classification

Source commit `445da1f7aa6293a587dd2e4bbc12e8cbaaf0dd53`. [Windows CI run 47132125152](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47132125152). 182 core assertions plus 12 installation assertions (194 total) passed. This includes 5 additional native Claude path checks, 7 additional HTTP status/access boundary checks and 12 additional structured Claude auth status checks since the 170-assertion build. Executable compilation, offline UI smoke test, icon and version resource checks, unsigned publication rejection and isolated installation succeeded. Tests are synthetic and do not establish actual Claude account access or successful model responses. No bypass or automated retry of denied provider access.

EXE SHA-256 `7e5aad6496e8325a72be4b27d2ec8b5458ae932f8dae6f143c7475631bef03ba`. Artifact 15737435107; archive SHA-256 `90db4c6bd69d788fb9c5663b74dbce9c4d6e7fdf104c639f68108be0821b0cd8`; expires 2026-12-10T14:55:01Z. Unsigned preview only.

## 2026-12-03 version 2.4.3 preview: MSIX proof and device readiness

Source commit `7d46046f032f9ec1a48bf259aeab922af064d041`. [Windows CI run 47133044316](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47133044316). 187 core assertions plus 12 installation assertions (199 total) passed, including 5 package-identity assertions. Executable compilation, offline UI self-test, sanitized readiness script, nine icon resolutions, three Store logo dimensions, unsigned publication rejection, and MSIX MakeAppx pack/unpack, synthetic identity and packaged binary hash validation all succeeded. The MSIX is unsigned with an explicitly synthetic identity and was not installed or submitted. No public certificate, Store account, certified release or live service acceptance obtained. Standalone EXE SHA-256 `8a64521e21f44246b4c61652ea4b130772517a8efc1840e0dfa083caf796181d`. Standalone artifact 15737886440; MSIX proof artifact 15738340887. Both expire on 2026-12-10. No stable release.

## 2026-12-03 version 2.4.4 preview: graphical local readiness

Source commit `ef6fd6c32d1e1fe9c8d4e0c8fdbc019ac59a3a6a`. [Windows CI run 47142758067](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47142758067). 199 core assertions and 12 isolated installation assertions passed (211 total), including 12 new local readiness assertions. GUI compilation, offline self-test, legacy readiness script check, MSIX packaging proof and icon checks passed. The user can invoke local inventory directly via Device readiness without running a downloaded PS1. Desktop discovery still invokes a fixed local PowerShell command. Report formatting and cancellation tested; actual new dialog interaction on the user's device not yet observed. Calculated SHA-256 is not independent proof of authenticity; signature is not evaluated by GUI report. No live Claude access, signed release, or full device acceptance established.

EXE SHA-256 `9b59a0100521da18e9ffec20a39398656258475197df82d62968b85ad1440adc`. Standalone artifact 15744119714; archive SHA-256 `8ff9ac5cc7e343d41d1681e2fbbab4368fe5bd41243a011a130e5fa24519ffcb`. Synthetic unsigned MSIX proof artifact 15743893396. Both expire 2026-12-10. No stable release.

## 2026-12-03 version 2.4.5 preview: workspace redesign and update state

Source commit `0f6ef409dfb7e84889fc182c436bf7e11bd3f638`. [Windows CI run 47144875706](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47144875706). 212 core assertions plus 12 installation assertions passed (224 total); 13 new update-state assertions. Offline UI smoke checks exercise page switching, both palettes, missing publisher trust, and no-update button disablement. Compilation, icon resources, legacy readiness script, installer checks and unsigned MSIX packing proof passed. No screenshot or actual user-device usability/DPI matrix verified. No live release-channel check or signed update confirmed. No publisher enrolled. The Update button is disabled until a fresh newer candidate and enrolled publisher trust are present. See [workspace documentation](WORKSPACE-2.4.5.md).

EXE SHA-256 `16eefa244b6055bf0f4e1261f6af487dd433d8dc674cd5f941e73385fda1285a`. Standalone artifact 15746235335, archive SHA-256 `eb7f74d3af0a23e87e43204ec9cc6c23e2e81511ab39272de21c71dc0cdb031f`. Synthetic unsigned MSIX artifact 15745977331. Both expire 2026-12-10. Unsigned preview only.

## 2026-12-03 version 2.4.6 preview: consolidated settings and localization

Source commit `5bd234a64417f59ed5eb12e6942ea9510eb77904`. [Windows CI run 47145736655](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47145736655). 226 core assertions plus 12 installation assertions passed (238 total), including 10 localization assertions and 4 settings migration/persistence assertions. Offline GUI smoke exercised Persian RTL content, English/German switching, preserved technical text direction and disabled update state. Compilation, readiness report and unsigned MSIX packing proof passed. Actual user-device rendering, translation completeness/native speaker review, DPI/accessibility matrix, production signing and signed update remain unverified. See [settings and localization](SETTINGS-LOCALIZATION.md).

EXE SHA-256 `8bd26c5fc55421b14e20a74c2e2e0cf438c7da4e098c7cfe39d2d69fd2912ee2`. Standalone artifact 15747755228, archive SHA-256 `61020cbe74341676c18e1879d5476b365c198cdee78c19186acdb3a8dea93d9e`. Synthetic unsigned MSIX artifact 15747535314. Both expire 2026-12-10. Unsigned preview only.

## 2026-12-03 2.4.7 preview
Source 166237ef2dc7e8325b77dbea97a460b158678f98, [Windows CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47148511192): 341 core assertions plus 12 isolated installation assertions (353 total), full 16-language offline GUI smoke, MSIX packing proof. EXE SHA-256 f8a7f4a05764a6e4764bbeac9747f35a7c9f53f5e6ef7acdec9fddf29660efa5; artifact 15747198314. No actual service access or signature verified.

## 2026-12-03 2.4.8 preview
Source 8fc430455baa3256cb4a2333db7d02dfc759ea5e; [Windows CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47149563950) passed 354 core assertions plus 12 isolated installation assertions (366 total), including 13 graphical preview installer core assertions, 16-language UI smoke, and synthetic unsigned MSIX packing. EXE SHA-256 396b14bf1bd5431c256590077966b464bfda16046b531b74a7dea64669d14b15. Artifact 15748682980 expires 2026-12-10T16:22:46Z. Actual installer dialog and live provider behavior not verified on user device.

## 2026-12-03 2.4.9 unsigned preview handoff

Tested source `20f32de41f78fcb6388cf0dfa87463b4f23ff622`; [Windows CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297) completed successfully. 369 core assertions and 12 isolated installation assertions passed (381 total), including 15 preview notice checks and GUI smoke for fresh/busy/expired/cleared preview controls and all 16 locales. Offline readiness self-test, icon checks, unsigned production-signing rejection and synthetic unsigned MSIX pack/unpack passed. This is an automated test record, not a security audit or live device/provider acceptance.

EXE SHA-256 `de19f2ddc0c01bb4a396562293bf18b66996e8be4e41efc842ea7873d7a157ad`. [Standalone artifact](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47150520297/artifacts/15748798950) expires 2026-12-10T16:27:53Z. Archive SHA-256 `ed7e8e4d5facce135fee48f20ccc56c8dbc3f706b447f8bfa7c5bbd082a833e1`. Synthetic MSIX proof 15748804035 is not a distribution package. The unsigned preview index is advanced to this exact verified source and artifact. No stable signed release or real signed update. Feature freeze for handoff; remaining acceptance is tracked in [handoff](HANDOFF-2.4.9.md).

## 2.4.10 — 2026-12-03
Source bbdfe73786d28294e371946b112832ffa1740871; [CI](https://github.com/Vaumis/vaumis-dev-launcher/actions/runs/47154761128) completed successfully (375 core + 12 install assertions = 387). CLI path workflow separately passed 28 assertions. EXE SHA-256 7f0e0ddfb334bd50727a9a75ffdf1ce2cc40ca548ab21e1ccd89214024a94a73; artifact 15748968541, expires 2026-12-10T16:48:51Z. The earlier preview index was stale (2.4.9); corrected to 2.4.10. Real-device retest pending.

## 2.4.11 preview
Source 35b113666898fb2ea40bcefb9e3e998b9849a8f5; Windows CI 47155858323 successful, 375 core + 12 installation assertions. EXE SHA-256 89fe6f9f43f7da378b92acea45aa93b7102b12c508618cea8d14828cb7aaf805; artifact 15751447237 expires 2026-12-10T16:55:42Z. Settings sections and notification smoke passed. Actual device update and visual acceptance pending.

## 2.4.12 verified build
Source 42420e799fa1ee0dee7a5a12d9a0737600eb6b38; CI 47158492422 successful. 407 automated core/install assertions including 20 independent appearance tests. EXE SHA-256 ed2aff06cb74f09a639d33bca690f033c61700c6fc2846a93303e56d79984365. Artifact 15750839921 expires 2026-12-10T17:07:44Z. Device acceptance pending; user reports functional and icon regressions.

## 2.4.49 verified public preview
Source `bc472b258406743f0eadae0144454f221846dbf7`; Windows run 49160704438, validation and publication succeeded. Release 480789418, tag `v2.4.49-preview`, ZIP SHA-256 `d1f59b4742590249476a7468643c1e837574a89aec8ccc804eca71a63cfa3b95`, EXE SHA-256 `55712f987e7411efa4bb085a1e1c86324f95787cab11446142526753c502fd1f`. Legacy notice points to the exact validated artifact 16696480422, expires 2026-12-20T20:40:55Z. Public notice points to the versioned release page, not the temporary Actions artifact; its 30-day metadata validity is independent of release asset lifetime. No unsigned automatic install. Real-device acceptance and publisher signing remain pending.

## 2.4.50 verified public preview
Source `0f8b5d082226fbacdadae826ff5512749a77f6d7`; Windows run 49300588020: validation and publication succeeded. Release 481717376, tag `v2.4.50-preview`, ZIP SHA-256 `415dc24386827072b20974db67d111bf6d56e432161770be6236c4d28f2b7e22`, EXE SHA-256 `87395b0a01251e75118d5eee9007d2409adc57b9fcb81a073f19942919e36590`. The draft assets were re-downloaded and hashed before publication; UTF-8 release notes verified. Legacy artifact 16760111712 expires 2026-12-21T13:49:12Z; public notice expiry 2027-01-13T13:49:32Z. No automatic unsigned install. Live provider/device acceptance and publisher signing remain outstanding.
